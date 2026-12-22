using System.Net;
using System.Security.Claims;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.WebPush;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>Mention recipients, concurrent checks and Discord decoupling.</summary>
public sealed class NotificationServiceMentionTests : IDisposable
{
    private const string PersonId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
    private const string TriggerId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

    private readonly SharedCacheDb _db = new();

    public void Dispose() => _db.Dispose();

    /// <summary>One in-memory database with a connection per context, so concurrent checks do not share one.</summary>
    private sealed class SharedCacheDb : IDbContextFactory<AppDbContext>, IDisposable
    {
        private readonly SqliteConnection _keeper;
        private readonly DbContextOptions<AppDbContext> _options;

        public SharedCacheDb()
        {
            var connectionString = $"Data Source=file:mention{Guid.NewGuid():N}?mode=memory&cache=shared;Foreign Keys=False";
            _keeper = new SqliteConnection(connectionString);
            _keeper.Open();
            _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options;
            using var db = new AppDbContext(_options);
            db.Database.EnsureCreated();
        }

        public AppDbContext CreateDbContext() => new(_options);

        public void Dispose() => _keeper.Dispose();
    }

    /// <summary>Holds creations until three are in flight.</summary>
    private sealed class GatedFactory(IDbContextFactory<AppDbContext> inner) : IDbContextFactory<AppDbContext>
    {
        private readonly TaskCompletionSource _two = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        /// <summary>Creations that reached the gate.</summary>
        public int Gated => Math.Max(0, Volatile.Read(ref _calls) - 1);

        /// <summary>Whether three creations were in flight at once.</summary>
        public bool Overlapped => _two.Task.IsCompletedSuccessfully;

        public AppDbContext CreateDbContext() => inner.CreateDbContext();

        public async Task<AppDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) > 1)
            {
                if (Volatile.Read(ref _calls) >= 3)
                {
                    _two.TrySetResult();
                }
                await _two.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return inner.CreateDbContext();
        }
    }

    private static NotificationService NewService(IDbContextFactory<AppDbContext> factory, NotificationBroadcaster broadcaster,
        IDiscordWebhookService discord)
        => new(factory, broadcaster, discord, Substitute.For<IDiscordDmService>(), Substitute.For<IDiscordDmQueue>(),
            Substitute.For<IWebPushQueue>(), DbFanOutGate.Unbounded, TestCache.Empty());

    private static string Id(int n) => $"{n:x8}-0000-0000-0000-000000000000";

    private static readonly string Lead = Id(1), Plain = Id(2), Partner = Id(3), Hrb = Id(4), Gone = Id(5);

    private static string Mention(string id) => $"@{{Agent:{id}}}";

    private static string Text(params string[] ids) => string.Join(" ", ids.Select(Mention));

    private static ClaimsPrincipal Trigger() => ClaimsPrincipalBuilder.Agent(TriggerId).Build();

    private HashSet<string> Notified()
    {
        using var db = _db.CreateDbContext();
        return db.Notifications.Select(n => n.RecipientId).ToHashSet();
    }

    [Fact]
    public async Task Mention_notifies_the_same_recipients_as_before()
    {
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(
                Seed.Agent(Lead, Rank.Director),
                Seed.Agent(Plain, Rank.Trainee),
                Seed.Agent(Partner, configure: a => { a.Rank = null; a.PartnerAgency = PartnerAgency.Parlament; }),
                Seed.Agent(Hrb, Rank.Trainee, configure: a => a.IsHRB = true),
                Seed.Agent(Gone, Rank.Director, AgentStatus.Pending));
            seed.People.Add(Seed.Person(PersonId, "Ziel"));
            seed.PartnerShares.Add(new() { EntityType = "Person", EntityId = PersonId, Agency = PartnerAgency.Parlament });
            seed.SaveChanges();
        }
        var svc = NewService(_db, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>());

        await svc.NotifyMentionedAsync(Text(Lead, Plain, Partner, Hrb, Gone), "t", "/x", "Person", PersonId, Trigger());

        Assert.Equal(new[] { Lead, Plain, Partner, Hrb }.Order(), Notified().Order());

        using (var db = _db.CreateDbContext())
        {
            db.Notifications.RemoveRange(db.Notifications);
            db.SaveChanges();
        }
        await svc.NotifyMentionedAsync(Text(Lead, Plain, Partner, Hrb), "t", "/x", "AdministrationWorkspace",
            "administration", Trigger());

        Assert.Equal(new[] { Hrb, Lead }.Order(), Notified().Order());
    }

    [Fact]
    public async Task Mention_reaches_supervision_on_classified_and_follows_archive_like_open_records()
    {
        const string Supervisor = "dddddddd-0000-0000-0000-000000000000";
        const string ArchivedId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(
                Seed.Agent(Lead, Rank.Director),
                Seed.Agent(Plain, Rank.Trainee),
                Seed.Agent(Supervisor, configure: a => { a.Rank = null; a.IsAdmin = true; }));
            seed.People.Add(Seed.Person(PersonId, "Geheim", p => p.SecrecyLevel = DocumentClassification.Leadership));
            seed.People.Add(Seed.Person(ArchivedId, "Alt", p => { p.IsArchived = true; }));
            seed.SaveChanges();
        }
        var svc = NewService(_db, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>());

        await svc.NotifyMentionedAsync(Text(Lead, Plain, Supervisor), "t", "/x", "Person", PersonId, Trigger());

        Assert.Equal(new[] { Lead, Supervisor }.Order(), Notified().Order());

        using (var db = _db.CreateDbContext())
        {
            db.Notifications.RemoveRange(db.Notifications);
            db.SaveChanges();
        }
        await svc.NotifyMentionedAsync(Text(Lead, Plain, Supervisor), "t", "/x", "Person", ArchivedId, Trigger());

        Assert.Equal(new[] { Lead, Plain, Supervisor }.Order(), Notified().Order());
    }

    [Fact]
    public async Task Mention_skips_recipients_who_may_not_see_the_record()
    {
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(
                Seed.Agent(Lead, Rank.Director),
                Seed.Agent(Plain, Rank.Trainee),
                Seed.Agent(Partner, configure: a => { a.Rank = null; a.PartnerAgency = PartnerAgency.Parlament; }));
            seed.People.Add(Seed.Person(PersonId, "Geheim", p => p.SecrecyLevel = DocumentClassification.Leadership));
            seed.SaveChanges();
        }
        var broadcasts = new List<string>();
        var broadcaster = new NotificationBroadcaster();
        broadcaster.Received += id => { lock (broadcasts) { broadcasts.Add(id); } };
        var svc = NewService(_db, broadcaster, Substitute.For<IDiscordWebhookService>());

        await svc.NotifyMentionedAsync(Text(Lead, Plain, Partner), "t", "/x", "Person", PersonId, Trigger());

        Assert.Equal([Lead], Notified());
        Assert.Equal([Lead], broadcasts);
    }

    [Fact]
    public async Task Mention_broadcasts_follow_the_order_of_the_recipients()
    {
        var ids = Enumerable.Range(10, 9).Select(Id).ToList();
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(ids.Select(id => Seed.Agent(id, Rank.Trainee)));
            seed.People.Add(Seed.Person(PersonId, "Ziel"));
            seed.SaveChanges();
        }
        var broadcasts = new List<string>();
        var broadcaster = new NotificationBroadcaster();
        broadcaster.Received += id => broadcasts.Add(id);
        var svc = NewService(_db, broadcaster, Substitute.For<IDiscordWebhookService>());
        List<string> expected;
        using (var db = _db.CreateDbContext())
        {
            expected = db.Users.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToList();
        }

        await svc.NotifyMentionedAsync(Text([.. ids]), "t", "/x", "Person", PersonId, Trigger());

        Assert.Equal(expected, broadcasts);
    }

    [Fact]
    public async Task Mention_checks_run_concurrently()
    {
        var ids = Enumerable.Range(10, 8).Select(Id).ToList();
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(ids.Select(id => Seed.Agent(id, Rank.Trainee)));
            seed.Laws.Add(new Law { Id = PersonId, LawBook = "StGB", Paragraph = "§ 1", Title = "Ziel" });
            seed.SaveChanges();
        }
        var gated = new GatedFactory(_db);
        var svc = NewService(gated, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>());

        // a law has no level, so each reader is asked
        await svc.NotifyMentionedAsync(Text([.. ids]), "t", "/x", nameof(Law), PersonId, Trigger())
            .WaitAsync(TimeSpan.FromSeconds(60));

        Assert.True(gated.Overlapped);
        Assert.True(gated.Gated >= ids.Count - 1);
        Assert.Equal(8, Notified().Count);
    }

    [Fact]
    public async Task Mentions_on_a_record_with_a_level_share_one_check()
    {
        var ids = Enumerable.Range(10, 8).Select(Id).ToList();
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.AddRange(ids.Select(id => Seed.Agent(id, Rank.Director)));
            seed.People.Add(Seed.Person(PersonId, "Ziel", p => p.SecrecyLevel = DocumentClassification.Leadership));
            seed.SaveChanges();
        }
        var contexts = new CallCountingFactory(_db);
        var svc = NewService(contexts, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>());

        await svc.NotifyMentionedAsync(Text([.. ids]), "t", "/x", "Person", PersonId, Trigger());

        Assert.Equal(8, Notified().Count);
        Assert.Equal(1, contexts.Created);
    }

    /// <summary>Counts how many contexts a call opens.</summary>
    private sealed class CallCountingFactory(IDbContextFactory<AppDbContext> inner) : IDbContextFactory<AppDbContext>
    {
        public int Created { get; private set; }

        public AppDbContext CreateDbContext()
        {
            Created++;
            return inner.CreateDbContext();
        }
    }

    [Fact]
    public async Task Mention_does_not_wait_on_discord()
    {
        using (var seed = _db.CreateDbContext())
        {
            seed.Users.Add(Seed.Agent(Lead, Rank.Director));
            seed.People.Add(Seed.Person(PersonId, "Ziel"));
            seed.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.DiscordEnabled, Value = "true" });
            seed.SystemSettings.Add(new SystemSetting
            {
                Key = SystemSettingKeys.DiscordWebhookPrefix + NotificationType.Mention,
                Value = "https://discord.test/api/webhooks/1/token",
            });
            seed.SaveChanges();
        }
        var hit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new HangingHandler(hit, release.Task);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("discord").Returns(_ => new HttpClient(handler, disposeHandler: false));
        var queue = new DiscordWebhookQueue();
        var worker = new DiscordWebhookWorker(queue, factory, NullLogger<DiscordWebhookWorker>.Instance);
        var discord = new DiscordWebhookService(factory, _db, new MemoryCache(new MemoryCacheOptions()),
            NullLogger<DiscordWebhookService>.Instance, new FakeBotRoutes(), new DiscordPostQueue(), queue,
            new ServiceCollection().BuildServiceProvider());
        var svc = NewService(_db, new NotificationBroadcaster(), discord);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await svc.NotifyMentionedAsync(Mention(Lead), "t", "/x", "Person", PersonId, Trigger())
                .WaitAsync(TimeSpan.FromSeconds(5));
            await hit.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            release.TrySetResult();
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Equal([Lead], Notified());
    }

    private sealed class HangingHandler(TaskCompletionSource hit, Task release) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            hit.TrySetResult();
            await release;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }
}
