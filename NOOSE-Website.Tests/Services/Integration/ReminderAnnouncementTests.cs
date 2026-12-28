using System.Security.Claims;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Followups;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Services.WebPush;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>A reminder with a time: announced once, at its moment, to the right people.</summary>
public sealed class ReminderAnnouncementTests : IDisposable
{
    private static readonly DateTime Now = Berlin(2026, 12, 28, 14);

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static DateTime Berlin(int y, int m, int d, int h, int min = 0) => MeetingTime.ToUtc(new DateTime(y, m, d, h, min, 0));

    private static ClaimsPrincipal Agent(string id = "me") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee).Build();

    private FollowupService Service() => new(_ctx.Factory, Substitute.For<INotificationService>());

    private void AddPerson(string id = "p1", string name = "Anna Akte", DocumentClassification level = DocumentClassification.None)
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(id, name, p => p.SecrecyLevel = level));
        db.SaveChanges();
    }

    private void AddAgent(string id, Rank rank = Rank.Trainee, Action<NavPreferences>? prefs = null, Action<NOOSE_Website.Data.Entities.Agent>? more = null)
    {
        var chosen = new NavPreferences();
        prefs?.Invoke(chosen);
        using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent(id, rank, configure: a =>
        {
            a.NavPreferencesJson = JsonSerializer.Serialize(chosen);
            more?.Invoke(a);
        }));
        db.SaveChanges();
    }

    private void Add(string id, DateTime due, bool hasTime = true, ReminderLead lead = ReminderLead.None, string? responsible = "me",
        string personId = "p1", Action<Followup>? configure = null)
    {
        var reminder = new Followup
        {
            Id = id, EntityType = nameof(Person), EntityId = personId, ResponsibleAgentId = responsible, CreatedById = responsible,
            DueAt = due, HasTime = hasTime, Lead = lead, Note = "Nachfragen",
        };
        configure?.Invoke(reminder);
        using var db = _ctx.NewContext();
        db.Followups.Add(reminder);
        db.SaveChanges();
    }

    private Followup Read(string id)
    {
        using var db = _ctx.NewContext();
        return db.Followups.IgnoreQueryFilters().AsNoTracking().Single(f => f.Id == id);
    }

    private async Task<int> RunAsync(DateTime at, INotificationService bell)
    {
        await using var db = _ctx.NewContext();
        return await FollowupDueWorker.NotifyDueAsync(db, bell, new WatchlistService(_ctx.Factory), at, CancellationToken.None);
    }

    private sealed class RecordingQueue : IDiscordDmQueue
    {
        public List<DiscordDmJob> Jobs { get; } = [];

        public ChannelReader<DiscordDmJob> Reader => throw new NotSupportedException();

        public void Enqueue(DiscordDmJob job)
        {
            lock (Jobs)
            {
                Jobs.Add(job);
            }
        }
    }

    private readonly RecordingQueue _direct = new();
    private readonly RecordingPushQueue _push = new();

    // real bell, recorded channels
    private NotificationService Bell()
    {
        var discord = Substitute.For<IDiscordWebhookService>();
        discord.GetConfigAsync(Arg.Any<CancellationToken>()).Returns(new DiscordWebhookConfig(true, DiscordWebhookConfig.DefaultBaseUrl,
            new Dictionary<NotificationType, string?>(), new Dictionary<NotificationType, string?>(), IncludeHeadline: true));
        var dm = Substitute.For<IDiscordDmService>();
        dm.PersonalActiveAsync(Arg.Any<CancellationToken>()).Returns(true);
        return new NotificationService(_ctx.Factory, new NotificationBroadcaster(), discord, dm, _direct, _push, DbFanOutGate.Unbounded, TestCache.Empty());
    }

    private List<(string Recipient, string Title, bool Read)> Told()
    {
        using var db = _ctx.NewContext();
        return db.Notifications.AsNoTracking().OrderBy(n => n.RecipientId).ToList().Select(n => (n.RecipientId, n.Title, n.ReadAt is not null)).ToList();
    }

    // ---------- the moment ----------

    [Theory]
    [InlineData(ReminderLead.None, 0)]
    [InlineData(ReminderLead.TenMinutes, 10)]
    [InlineData(ReminderLead.OneHour, 60)]
    [InlineData(ReminderLead.OneDay, 1440)]
    public async Task It_comes_at_its_moment_and_only_once(ReminderLead lead, int minutes)
    {
        AddPerson();
        AddAgent("me");
        var due = Berlin(2026, 12, 30, 18, 30);
        Add("f", due, lead: lead);
        var moment = due.AddMinutes(-minutes);

        Assert.Equal(0, await RunAsync(moment.AddSeconds(-1), Bell()));
        Assert.Empty(Told());
        Assert.Equal(1, await RunAsync(moment, Bell()));
        // after a restart
        Assert.Equal(0, await RunAsync(moment.AddMinutes(1), Bell()));
        Assert.Equal(0, await RunAsync(due, Bell()));

        Assert.Single(Told());
        Assert.Equal(moment, Read("f").NotifiedAt);
    }

    [Fact]
    public async Task A_whole_day_comes_as_before_whatever_is_stored_beside_it()
    {
        AddPerson();
        AddAgent("me");
        Add("f", Berlin(2026, 12, 29, 0), hasTime: false, lead: ReminderLead.OneDay);

        Assert.Equal(0, await RunAsync(Berlin(2026, 12, 28, 23, 59), Bell()));
        Assert.Equal(1, await RunAsync(Berlin(2026, 12, 29, 0), Bell()));

        Assert.Equal("Reminder fällig: „Anna Akte (" + CaseNumber("p1") + ")“, Nachfragen", Assert.Single(Told()).Title);
    }

    [Theory]
    [InlineData(3, 29)]
    [InlineData(10, 25)]
    public async Task A_day_ahead_keeps_its_clock_when_the_clocks_change(int month, int day)
    {
        AddPerson();
        AddAgent("me");
        Add("f", Berlin(2026, month, day, 18), lead: ReminderLead.OneDay);
        var before = Berlin(2026, month, day - 1, 18);

        Assert.Equal(0, await RunAsync(before.AddMinutes(-1), Bell()));
        Assert.Equal(1, await RunAsync(before, Bell()));
    }

    [Fact]
    public async Task What_was_missed_while_the_app_was_down_comes_afterwards()
    {
        AddPerson();
        AddAgent("me");
        Add("f", Berlin(2026, 12, 28, 13), lead: ReminderLead.TenMinutes);

        Assert.Equal(1, await RunAsync(Now, Bell()));

        Assert.StartsWith("Reminder um 13 Uhr:", Assert.Single(Told()).Title);
    }

    // ---------- races ----------

    [Fact]
    public async Task Two_workers_tell_everyone_once()
    {
        AddPerson();
        AddAgent("me");
        Add("f", Now);
        var second = 0;
        // runs before the claim
        var watchlist = Substitute.For<IWatchlistService>();
        watchlist.GetFollowerIdsAsync(default!, default!, default).ReturnsForAnyArgs(async _ =>
        {
            second = await RunAsync(Now, Bell());
            return new List<string>();
        });

        await using var db = _ctx.NewContext();
        var first = await FollowupDueWorker.NotifyDueAsync(db, Bell(), watchlist, Now, CancellationToken.None);

        Assert.Equal((0, 1), (first, second));
        Assert.Single(Told());
    }

    [Fact]
    public async Task A_failure_before_anyone_was_told_leaves_it_for_the_next_run()
    {
        AddPerson();
        AddAgent("me");
        Add("f", Now);
        Add("g", Now.AddMinutes(-1), configure: f => f.Note = "Zweiter");
        var broken = Substitute.For<INotificationService>();
        broken.NotifyReminderAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException("weg")));

        Assert.Equal(0, await RunAsync(Now, broken));
        Assert.Null(Read("f").NotifiedAt);
        Assert.Null(Read("g").NotifiedAt);

        Assert.Equal(2, await RunAsync(Now.AddSeconds(30), Bell()));
    }

    // ---------- changes ----------

    [Fact]
    public async Task A_new_day_time_or_lead_announces_it_again()
    {
        AddPerson();
        AddAgent("me");
        var due = Berlin(2026, 12, 30, 18, 30);
        foreach (var input in new[]
                 {
                     new FollowupInput(due.AddDays(1), "Nachfragen", "me", true, ReminderLead.TenMinutes),
                     new FollowupInput(due.AddMinutes(15), "Nachfragen", "me", true, ReminderLead.TenMinutes),
                     new FollowupInput(due, "Nachfragen", "me", true, ReminderLead.OneHour),
                     new FollowupInput(due, "Nachfragen", "me"),
                 })
        {
            var id = Guid.NewGuid().ToString();
            Add(id, due, lead: ReminderLead.TenMinutes, configure: f => (f.NotifiedAt, f.EscalatedAt) = (Now, Now));

            await Service().RefreshAsync(id, input, Agent());

            Assert.Null(Read(id).NotifiedAt);
        }
    }

    [Fact]
    public async Task A_new_note_or_the_same_whole_day_stays_quiet()
    {
        AddPerson();
        AddAgent("me");
        var due = Berlin(2026, 12, 30, 18, 30);
        Add("timed", due, configure: f => f.NotifiedAt = Now);
        // older Discord entry
        Add("whole", due, hasTime: false, configure: f => f.NotifiedAt = Now);

        await Service().RefreshAsync("timed", new FollowupInput(due, "Neu", "me", true), Agent());
        await Service().RefreshAsync("whole", new FollowupInput(Berlin(2026, 12, 30, 0), "Neu", "me"), Agent());

        Assert.Equal(("Neu", Now), (Read("timed").Note, Read("timed").NotifiedAt));
        Assert.Equal((due, Now), (Read("whole").DueAt, Read("whole").NotifiedAt));
    }

    [Fact]
    public async Task Only_the_lead_changed_keeps_the_notice_to_the_leadership()
    {
        AddPerson();
        Add("f", Berlin(2026, 12, 1, 9), configure: f => (f.NotifiedAt, f.EscalatedAt) = (Now, Now));

        await Service().RefreshAsync("f", new FollowupInput(Berlin(2026, 12, 1, 9), "Nachfragen", "me", true, ReminderLead.OneHour), Agent());

        Assert.Null(Read("f").NotifiedAt);
        Assert.Equal(Now, Read("f").EscalatedAt);
    }

    [Fact]
    public async Task Postponing_keeps_time_and_lead()
    {
        AddPerson();
        var clock = MeetingTime.ToUtc(MeetingTime.Local(DateTime.UtcNow).Date.AddDays(3).AddHours(18).AddMinutes(30));
        Add("f", clock, lead: ReminderLead.TenMinutes, configure: f => f.NotifiedAt = Now);

        await Service().PostponeAsync("f", 7, Agent());

        var f = Read("f");
        Assert.Equal(MeetingTime.Local(clock).AddDays(7), MeetingTime.Local(f.DueAt));
        Assert.Equal((true, ReminderLead.TenMinutes, (DateTime?)null), (f.HasTime, f.Lead, f.NotifiedAt));
    }

    [Fact]
    public async Task Done_deleted_or_moved_before_the_moment_it_never_comes()
    {
        AddPerson();
        AddAgent("me");
        foreach (var id in new[] { "done", "deleted", "moved" })
        {
            Add(id, Now, configure: f => f.IsDeleted = id == "deleted");
        }
        await Service().CompleteAsync("done", Agent());
        await Service().RefreshAsync("moved", new FollowupInput(Now.AddDays(1), null, "me", true), Agent());

        Assert.Equal(0, await RunAsync(Now, Bell()));

        Assert.Empty(Told());
        Assert.All(new[] { "done", "deleted", "moved" }, id => Assert.Null(Read(id).NotifiedAt));
    }

    [Fact]
    public async Task A_lead_that_is_already_over_comes_at_once()
    {
        AddPerson();
        AddAgent("me");
        await Service().CreateAsync(nameof(Person), "p1", new FollowupInput(Now.AddMinutes(20), "x", null, true, ReminderLead.OneHour), Agent());

        Assert.Equal(1, await RunAsync(Now, Bell()));

        Assert.StartsWith("Reminder in 20 Minuten:", Assert.Single(Told()).Title);
    }

    [Fact]
    public async Task A_whole_day_stores_no_lead_and_an_unknown_one_is_refused()
    {
        AddPerson();
        var id = await Service().CreateAsync(nameof(Person), "p1", new FollowupInput(Now, null, null, false, ReminderLead.OneDay), Agent());

        Assert.Equal((false, ReminderLead.None), (Read(id).HasTime, Read(id).Lead));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Service().CreateAsync(nameof(Person), "p1", new FollowupInput(Now, null, null, true, (ReminderLead)7), Agent()));
    }

    // ---------- rights ----------

    [Fact]
    public async Task Only_who_may_open_the_record_is_told_and_each_once()
    {
        AddPerson("vs", "Geheime Akte", DocumentClassification.DepartmentGiu);
        AddAgent("me");
        AddAgent("chief", Rank.AssistantDirector);
        AddAgent("aufsicht", Rank.SpecialAgent, more: a => a.IsTeamLead = true);
        AddAgent("lspd", more: a => a.PartnerAgency = PartnerAgency.LSPD);
        Add("f", Now, personId: "vs", responsible: "chief");
        using (var db = _ctx.NewContext())
        {
            db.Watchlists.AddRange(new[] { "me", "chief", "aufsicht", "lspd" }
                .Select(id => new WatchlistEntry { AgentId = id, EntityType = nameof(Person), EntityId = "vs" }));
            db.SaveChanges();
        }

        await RunAsync(Now, Bell());

        Assert.Equal(["aufsicht", "chief"], Told().Select(t => t.Recipient));
    }

    [Fact]
    public async Task Who_only_reads_sets_and_changes_nothing()
    {
        AddPerson();
        Add("f", Now);
        var input = new FollowupInput(Now.AddDays(1), "x", null, true, ReminderLead.OneHour);
        var supervision = ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();
        var partner = ClaimsPrincipalBuilder.Agent("lspd").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

        var demo = ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build();

        foreach (var reader in new[] { supervision, partner, demo })
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RefreshAsync("f", input, reader));
        }
        // readable, not theirs
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RefreshAsync("f", input, Agent("other")));

        Assert.Equal((Now, ReminderLead.None), (Read("f").DueAt, Read("f").Lead));
        Assert.False(Assert.Single(await Service().GetForRecordAsync(nameof(Person), "p1", supervision)).MayEdit);
    }

    // ---------- channels ----------

    [Fact]
    public async Task Bell_push_and_discord_follow_what_the_agent_has_set()
    {
        AddPerson();
        const string bot = "111111111111111111";
        AddAgent("me", more: a => a.DiscordId = bot);
        AddAgent("quiet", prefs: p => p.MutedNotifications.Add(nameof(NotificationType.Followup)), more: a => a.DiscordId = "222222222222222222");
        AddAgent("offline", prefs: p => p.MutedPings.Add(nameof(NotificationType.Followup)), more: a => a.DiscordId = "333333333333333333");
        Add("f", Now.AddMinutes(10), lead: ReminderLead.TenMinutes);
        using (var db = _ctx.NewContext())
        {
            db.Watchlists.AddRange(new[] { "quiet", "offline" }.Select(id => new WatchlistEntry { AgentId = id, EntityType = nameof(Person), EntityId = "p1" }));
            db.SaveChanges();
        }

        await RunAsync(Now, Bell());

        Assert.Equal([("me", false), ("offline", false), ("quiet", true)], Told().Select(t => (t.Recipient, t.Read)));
        Assert.Equal(["me", "quiet"], _direct.Jobs.Select(j => j.AgentId).Order());
        Assert.Equal(["me", "quiet"], _push.Jobs.Select(j => j.AgentId).Order());
        // time, never the record
        Assert.All(_direct.Jobs, j =>
        {
            Assert.StartsWith("⏰ Ein Reminder ist in 10 Minuten fällig.", j.Content);
            Assert.DoesNotContain("Anna", j.Content);
            Assert.DoesNotContain("Nachfragen", j.Content);
        });
        Assert.All(_push.Jobs, j => Assert.StartsWith("Reminder in 10 Minuten: „Anna Akte", j.Body));
    }

    private string CaseNumber(string personId)
    {
        using var db = _ctx.NewContext();
        return db.People.Single(p => p.Id == personId).CaseNumber;
    }
}
