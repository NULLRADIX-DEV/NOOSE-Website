using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Tickets;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Discord;

/// <summary>Bot DMs to a citizen: fixed sentence, only when allowed, never a channel.</summary>
public sealed class CitizenDmServiceTests
{
    private const string CitizenId = "buerger1";
    private const string Snowflake = "444444444444444444";
    private const string Href = "/buerger/tickets/FIB-T-2026-0001";

    private sealed class RecordingQueue : IDiscordDmQueue
    {
        public List<DiscordDmJob> Jobs { get; } = [];

        public ChannelReader<DiscordDmJob> Reader => throw new NotSupportedException();

        public void Enqueue(DiscordDmJob job) => Jobs.Add(job);
    }

    private static (CitizenDmService Service, RecordingQueue Queue) NewService(SqliteTestContext ctx,
        bool citizens = true, bool bot = true)
    {
        var dm = Substitute.For<IDiscordDmService>();
        dm.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new DiscordDmSettings(false, false, bot, DiscordDmSettings.DefaultInviteLink, citizens));
        var webhook = Substitute.For<IDiscordWebhookService>();
        webhook.GetConfigAsync(Arg.Any<CancellationToken>())
            .Returns(new DiscordWebhookConfig(true, DiscordWebhookConfig.DefaultBaseUrl,
                new Dictionary<NotificationType, string?>(), new Dictionary<NotificationType, string?>(), false));
        var queue = new RecordingQueue();
        return (new CitizenDmService(ctx.Factory, dm, webhook, queue, NullLogger<CitizenDmService>.Instance), queue);
    }

    private static SqliteTestContext Seeded(string discordId = Snowflake)
    {
        var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent(CitizenId, configure: a =>
        {
            a.Rank = null;
            a.Status = AgentStatus.Civilian;
            a.DiscordId = discordId;
        }));
        db.SaveChanges();
        return ctx;
    }

    private static void SeedUnread(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Notifications.Add(new Notification
        {
            RecipientId = CitizenId,
            Type = NotificationType.PublicTicketAnswered,
            Title = "Neues zu deinem Ticket",
            Href = Href,
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task The_message_is_a_fixed_sentence_and_the_link_and_never_falls_back()
    {
        using var ctx = Seeded();
        var (service, queue) = NewService(ctx);

        await service.SendAsync(CitizenId, CitizenDmKind.TicketAnswered, "FIB-T-2026-0001", Href,
            NotificationType.PublicTicketAnswered);

        var job = Assert.Single(queue.Jobs);
        Assert.Equal(new DiscordDmJob(CitizenId, Snowflake,
            "📨 Es gibt eine Antwort zu deinem Ticket FIB-T-2026-0001.\nhttps://fibhq.com" + Href, null, null), job);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Nothing_goes_out_while_the_switch_is_off_or_the_bot_has_no_token(bool citizens, bool bot)
    {
        using var ctx = Seeded();
        var (service, queue) = NewService(ctx, citizens, bot);

        await service.SendAsync(CitizenId, CitizenDmKind.TicketAnswered, "FIB-T-2026-0001", Href,
            NotificationType.PublicTicketAnswered);

        Assert.Empty(queue.Jobs);
        Assert.False(await service.ActiveAsync());
    }

    [Fact]
    public async Task An_account_without_discord_gets_nothing()
    {
        using var ctx = Seeded(discordId: "");
        var (service, queue) = NewService(ctx);

        await service.SendAsync(CitizenId, CitizenDmKind.TipQuestion, "FIB-H-2026-0001", "/buerger/hinweise/x",
            NotificationType.PublicTipAnswered);

        Assert.Empty(queue.Jobs);
    }

    [Fact]
    public async Task A_running_conversation_writes_once_until_the_citizen_has_looked()
    {
        using var ctx = Seeded();
        SeedUnread(ctx);
        var (service, queue) = NewService(ctx);

        await service.SendAsync(CitizenId, CitizenDmKind.TicketAnswered, "FIB-T-2026-0001", Href,
            NotificationType.PublicTicketAnswered);
        Assert.Empty(queue.Jobs);

        // closure always sends
        await service.SendAsync(CitizenId, CitizenDmKind.TicketClosed, "FIB-T-2026-0001", Href,
            NotificationType.PublicTicketAnswered);
        Assert.Single(queue.Jobs);
    }

    [Fact]
    public void Every_sentence_names_the_case_number_and_nothing_else_from_the_record()
    {
        foreach (var kind in Enum.GetValues<CitizenDmKind>())
        {
            var text = CitizenDmTexts.Compose(kind, "FIB-X-1", "https://fibhq.com", "/buerger/x");
            Assert.Contains("FIB-X-1", text);
            Assert.DoesNotContain("<@", text);
            Assert.EndsWith("\nhttps://fibhq.com/buerger/x", text);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_ticket_reminder_writes_only_to_who_chose_it(bool chosen)
    {
        using var ctx = new SqliteTestContext();
        var now = new DateTime(2026, 9, 20, 12, 0, 0, DateTimeKind.Utc);
        await using (var db = ctx.NewContext())
        {
            db.BuergerProfile.Add(new BuergerProfil { Id = "p1", UserId = CitizenId, FirstName = "Mara", LastName = "Klein" });
            db.Tickets.Add(new Ticket
            {
                Id = "t1",
                CaseNumber = "FIB-T-2026-0001",
                Subject = "Fahrzeug",
                CitizenProfileId = "p1",
                Status = TicketStatus.WartetAufBuerger,
                LastActivityAt = now - TicketRules.NudgeAfter - TimeSpan.FromHours(1),
                NotifyByDiscord = chosen,
            });
            await db.SaveChangesAsync();
        }
        var citizenDm = Substitute.For<ICitizenDmService>();

        await using (var db = ctx.NewContext())
        {
            await TicketFollowupWorker.SweepAsync(db, Substitute.For<INotificationService>(), now,
                CancellationToken.None, citizenDm);
        }

        await citizenDm.Received(chosen ? 1 : 0).SendAsync(CitizenId, CitizenDmKind.TicketWaiting, "FIB-T-2026-0001",
            Href, NotificationType.PublicTicketAnswered, Arg.Any<CancellationToken>());
    }
}
