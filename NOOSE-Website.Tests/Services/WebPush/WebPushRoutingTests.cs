using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Services.WebPush;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.WebPush;

/// <summary>A phone push goes where a Discord ping would go, and nowhere else.</summary>
public sealed class WebPushRoutingTests
{
    private static readonly DateTime Evening = MeetingTime.ToUtc(new DateTime(2026, 10, 13, 18, 30, 0));

    private sealed class ThrowingQueue : IWebPushQueue
    {
        public bool Configured => true;

        public ChannelReader<WebPushJob> Reader => throw new NotSupportedException();

        public void Enqueue(WebPushJob job) => throw new InvalidOperationException("kaputt");
    }

    private static IDiscordDmService Dm(bool on)
    {
        var dm = Substitute.For<IDiscordDmService>();
        dm.PersonalActiveAsync(Arg.Any<CancellationToken>()).Returns(on);
        dm.ApplicantsActiveAsync(Arg.Any<CancellationToken>()).Returns(on);
        return dm;
    }

    private static IDiscordWebhookService DiscordOff()
    {
        var discord = Substitute.For<IDiscordWebhookService>();
        discord.GetConfigAsync(Arg.Any<CancellationToken>())
            .Returns(new DiscordWebhookConfig(false, DiscordWebhookConfig.DefaultBaseUrl,
                new Dictionary<NotificationType, string?>(), new Dictionary<NotificationType, string?>(),
                IncludeHeadline: true));
        return discord;
    }

    private static NotificationService NewService(SqliteTestContext ctx, IWebPushQueue pushes)
        => new(ctx.Factory, new NotificationBroadcaster(), DiscordOff(), Dm(false), Substitute.For<IDiscordDmQueue>(), pushes, DbFanOutGate.Unbounded, TestCache.Empty());

    private static void SeedAgent(SqliteTestContext ctx, string id, Action<NavPreferences>? prefs = null,
        AgentStatus status = AgentStatus.Active, string? discordId = null)
    {
        var p = new NavPreferences();
        prefs?.Invoke(p);
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent(id, status: status, configure: a =>
        {
            a.NavPreferencesJson = JsonSerializer.Serialize(p);
            a.DiscordId = discordId ?? $"unverknuepft-{id}";
        }));
        db.SaveChanges();
    }

    [Fact]
    public async Task Only_who_wants_it_now_gets_a_push_even_with_Discord_off()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "sofort");
        SeedAgent(ctx, "gesammelt", p => p.DigestPings.Add(nameof(NotificationType.JobAssigned)));
        SeedAgent(ctx, "nie", p => p.MutedPings.Add(nameof(NotificationType.JobAssigned)));
        var pushes = new RecordingPushQueue();

        await NewService(ctx, pushes).NotifyManyAsync(["sofort", "gesammelt", "nie"], NotificationType.JobAssigned,
            "Neue Aufgabe", "/aufgaben/1", triggerId: null);

        var job = Assert.Single(pushes.Jobs);
        Assert.Equal("sofort", job.AgentId);
        Assert.Equal("Neue Aufgabe", job.Body);
        Assert.Equal("/aufgaben/1", job.Href);
    }

    [Fact]
    public async Task A_role_category_nobody_switched_on_pushes_nobody()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        var pushes = new RecordingPushQueue();

        await NewService(ctx, pushes).NotifyManyAsync(["a1"], NotificationType.Announcement, "Ankündigung",
            "/brett/1", triggerId: null);

        Assert.Empty(pushes.Jobs);
    }

    [Fact]
    public async Task The_alarm_always_pushes_and_wakes_the_phone()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", p => p.MutedPings.Add(nameof(NotificationType.EmergencyAlarm)));
        SeedAgent(ctx, "a2");
        var pushes = new RecordingPushQueue();

        await NewService(ctx, pushes).NotifyManyAsync(["a1", "a2"], NotificationType.EmergencyAlarm, "Einsatzalarm",
            "/einsatzalarme/x", triggerId: null);

        Assert.Equal(["a1", "a2"], pushes.Jobs.Select(j => j.AgentId).Order());
        Assert.All(pushes.Jobs, j => Assert.Equal(WebPushUrgency.High, j.Urgency));
    }

    [Fact]
    public async Task A_fold_pushes_nothing_new()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        var pushes = new RecordingPushQueue();
        var service = NewService(ctx, pushes);

        await service.NotifyOnceAsync("a1", NotificationType.Mention, "Neue Nachricht", "/chat/1");
        await service.NotifyOnceAsync("a1", NotificationType.Mention, "Noch eine Nachricht", "/chat/1");

        Assert.Single(pushes.Jobs);
    }

    [Fact]
    public async Task A_broken_queue_never_fails_the_write()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");

        await NewService(ctx, new ThrowingQueue()).NotifyManyAsync(["a1"], NotificationType.InactivityNudge,
            "Bitte melde dich", "/profil", triggerId: null);

        using var db = ctx.NewContext();
        Assert.Single(db.Notifications);
    }

    [Fact]
    public async Task Without_keys_nothing_is_queued()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        var pushes = new RecordingPushQueue(configured: false);

        await NewService(ctx, pushes).NotifyManyAsync(["a1"], NotificationType.JobAssigned, "Neue Aufgabe",
            "/aufgaben/1", triggerId: null);

        Assert.Empty(pushes.Jobs);
    }

    [Fact]
    public async Task The_digest_reaches_an_unlinked_agent_by_push_with_counts_only()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", p => p.DigestPings.Add(nameof(NotificationType.JobAssigned)));
        using (var db = ctx.NewContext())
        {
            db.Notifications.Add(new Notification
            {
                RecipientId = "a1", Type = NotificationType.JobAssigned, Title = "Geheimer Aktentitel",
                Href = "/aufgaben/1", CreatedAt = Evening.AddHours(-2),
            });
            db.SaveChanges();
        }
        var pushes = new RecordingPushQueue();
        var digest = new PingDigestService(ctx.Factory, DiscordOff(), Dm(false), Substitute.For<IDiscordDmQueue>(), pushes,
            NullLogger<PingDigestService>.Instance);

        await digest.RunDueAsync(Evening);

        var job = Assert.Single(pushes.Jobs);
        Assert.Equal("a1", job.AgentId);
        Assert.DoesNotContain("Geheimer", job.Body);
        Assert.Contains("1×", job.Body);
        Assert.Equal(WebPushUrgency.Low, job.Urgency);
    }

    [Fact]
    public async Task An_applicant_gets_the_push_even_with_Discord_messages_off()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "b1", status: AgentStatus.Applicant);
        var pushes = new RecordingPushQueue();
        var notifier = new ApplicantDmNotifier(ctx.Factory, Dm(false), DiscordOff(), new DiscordDmQueue(), pushes,
            Substitute.For<ILogger<ApplicantDmNotifier>>());

        await notifier.NotifyAsync("b1", ApplicantDmEvent.StatusChanged);

        var job = Assert.Single(pushes.Jobs);
        Assert.Equal(ApplicantDmTexts.For(ApplicantDmEvent.StatusChanged).Text, job.Body);
        Assert.Equal(PushRules.ApplicantTitle, job.Title);
    }
}
