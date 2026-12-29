using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>"Jetzt wichtig" of a person record.</summary>
public sealed class RecordUrgencyServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ClaimsPrincipal Leader() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static ClaimsPrincipal Junior() => ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build();

    private static ClaimsPrincipal Partner() => ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build();

    private static TimelineEntry Entry(string title)
        => new(Now.AddHours(-1), TimelineCategory.Comment, title, null, null, null, ActorId: "other");

    private static RecordUrgencyService Build(SqliteTestContext ctx, DateTime? since = null,
        IReadOnlyList<TimelineEntry>? news = null, PublicWantedBanner? banner = null, IAccessLogService? log = null)
    {
        if (log is null)
        {
            log = Substitute.For<IAccessLogService>();
            log.PreviousVisitAsync(default!, default!, default).ReturnsForAnyArgs(since);
        }

        var timeline = Substitute.For<ITimelineService>();
        timeline.GetNewSinceAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(news ?? []);
        var wanted = Substitute.For<IPublicWantedService>();
        wanted.GetBannerForPersonAsync(default!, default).ReturnsForAnyArgs(banner);

        var cache = new MemoryCache(new MemoryCacheOptions());
        var policy = new PartnerVisibilityPolicyService(ctx.Factory, new PartnerUnitService(ctx.Factory, cache), cache,
            new PartnerReleaseGeneration());
        return new RecordUrgencyService(ctx.Factory, policy, log, timeline, wanted);
    }

    // p1 has everything, p2 is classified
    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.People.AddRange(
            Seed.Person("p1", "Alpha"),
            Seed.Person("p2", "Bravo", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.Followups.AddRange(
            new Followup { EntityType = nameof(Person), EntityId = "p1", DueAt = Now.AddDays(-1), Note = "Jünger" },
            new Followup { EntityType = nameof(Person), EntityId = "p1", DueAt = Now.AddDays(-3), Note = "Älter" },
            new Followup { EntityType = nameof(Person), EntityId = "p1", DueAt = Now.AddDays(3), Note = "Später" },
            new Followup { EntityType = nameof(Person), EntityId = "p1", DueAt = Now.AddDays(-5), Done = true },
            new Followup { EntityType = nameof(Person), EntityId = "p2", DueAt = Now.AddDays(-1) });
        db.Warrants.AddRange(
            new Warrant { CaseNumber = "A-1", PersonId = "p1", Type = WarrantType.Arrest, Status = WarrantStatus.Signed, ValidUntil = Now.AddDays(1) },
            new Warrant { CaseNumber = "A-2", PersonId = "p1", Status = WarrantStatus.Signed, ValidUntil = Now.AddDays(10) },
            new Warrant { CaseNumber = "A-3", PersonId = "p1", Status = WarrantStatus.Requested, ValidUntil = Now.AddDays(1) },
            new Warrant { CaseNumber = "A-4", PersonId = "p1", Status = WarrantStatus.Signed, ValidUntil = Now.AddDays(-1) });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "p1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    [Theory]
    [InlineData("PersonGroup", "/personengruppen")]
    [InlineData("Party", "/parteien")]
    public async Task A_group_and_a_party_name_their_due_followups_and_news(string type, string list)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.PersonGroups.Add(new PersonGroup { Id = "x1", CaseNumber = "G-1", Name = "Hafen" });
            db.Parties.Add(new Party { Id = "x1", CaseNumber = "PT-1", Name = "Liste" });
            db.Followups.Add(new Followup { EntityType = type, EntityId = "x1", DueAt = Now.AddDays(-1), Note = "Prüfen" });
            await db.SaveChangesAsync();
        }

        var lines = await Build(ctx, since: Now.AddDays(-2), news: [Entry("Neue Notiz")]).GetAsync(type, "x1", Leader());

        Assert.Equal(new[] { $"{list}/x1?tab=wiedervorlagen", $"{list}/x1?tab=historie" }, lines.Select(l => l.Href));
        // an unreleased record says nothing to a partner
        Assert.Empty(await Build(ctx).GetAsync(type, "x1", Partner()));
    }

    [Fact]
    public async Task A_faction_names_its_due_followups_and_news()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Factions.Add(Seed.Faction("f1", "Vagos"));
            db.Followups.Add(new Followup { EntityType = "Faction", EntityId = "f1", DueAt = Now.AddDays(-1), Note = "Prüfen" });
            await db.SaveChangesAsync();
        }

        var lines = await Build(ctx, since: Now.AddDays(-2), news: [Entry("Neue Notiz")]).GetAsync("Faction", "f1", Leader());

        Assert.Equal(new[] { "/fraktionen/f1?tab=wiedervorlagen", "/fraktionen/f1?tab=historie" }, lines.Select(l => l.Href));
    }

    [Fact]
    public async Task Urgency_lists_due_followups_expiring_warrants_and_news_in_that_order()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var visit = Now.AddDays(-2);
        var service = Build(ctx, visit, [Entry("Notiz"), Entry("Foto"), Entry("Dok")],
            new PublicWantedBanner("F-1", PublicWantedStatus.Beantragt, null));

        var lines = await service.GetAsync(nameof(Person), "p1", Leader());

        Assert.Equal(
            new[] { "Reminder seit drei Tagen fällig", "Reminder seit gestern fällig", "Anordnung läuft morgen ab",
                "Drei neue Einträge seit deinem letzten Besuch", "Öffentliche Ausschreibung ist beantragt" },
            lines.Select(l => l.Title));
        Assert.Equal(new[] { "Älter", "Jünger", "Festnahmeanordnung noch nicht vollstreckt", $"3 Notizen. {LastHere(visit)}", "Wartet auf eine Entscheidung" },
            lines.Select(l => l.Sub));
        Assert.Equal(
            new[] { "wiedervorlagen", "wiedervorlagen", "anordnungen", "historie", "oeffentlich" }.Select(t => $"/personen/p1?tab={t}"),
            lines.Select(l => l.Href));
        Assert.Equal(new[] { true, true, true, false, false }, lines.Select(l => l.Pressing));
    }

    [Fact]
    public async Task Urgency_skips_what_the_viewer_may_not_read()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx, Now.AddDays(-2), [Entry("Notiz")],
            new PublicWantedBanner("F-1", PublicWantedStatus.Beantragt, null));

        Assert.Empty(await service.GetAsync(nameof(Person), "p2", Junior()));
        Assert.Empty(await service.GetAsync(nameof(Person), "p2", Partner()));

        // released record, followups themselves not released
        var partner = Assert.Single(await service.GetAsync(nameof(Person), "p1", Partner()));
        Assert.Equal("/personen/p1?tab=historie", partner.Href);
        Assert.Equal("Ein neuer Eintrag seit Ihrem letzten Besuch", partner.Title);
        Assert.StartsWith("1 Notiz. Sie waren zuletzt ", partner.Sub, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Urgency_without_a_previous_visit_names_no_news()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var lines = await Build(ctx, news: [Entry("Notiz")]).GetAsync(nameof(Person), "p1", Leader());
        var given = await Build(ctx).GetWithNewsAsync(nameof(Person), "p1", Leader(), [Entry("Notiz")]);

        Assert.DoesNotContain(lines, l => l.Href!.EndsWith("historie", StringComparison.Ordinal));
        Assert.Contains(given, l => l.Title == "Ein neuer Eintrag seit deinem letzten Besuch" && l.Sub == "1 Notiz");
    }

    [Fact]
    public async Task News_name_their_kinds_and_the_last_visit()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var visit = Now.AddDays(-3);
        TimelineEntry[] news =
        [
            Entry("Notiz"),
            Entry("Verdachtsfall") with { Category = TimelineCategory.Classification },
            Entry("Verhör") with { Category = TimelineCategory.Doc },
            Entry("Notiz"),
        ];

        var lines = await Build(ctx).GetWithNewsAsync(nameof(Person), "p1", Leader(), news, visit);

        var line = Assert.Single(lines, l => l.Href!.EndsWith("historie", StringComparison.Ordinal));
        Assert.Equal("Vier neue Einträge seit deinem letzten Besuch", line.Title);
        Assert.Equal($"Einstufung geändert, 1 Dok und 2 Notizen. {LastHere(visit)}", line.Sub);
    }

    private static string LastHere(DateTime visit)
        => $"Du warst zuletzt {RecordVisits.VisitLabel(MeetingTime.Local(visit), MeetingTime.Local(DateTime.UtcNow))} hier.";

    [Fact]
    public async Task Urgency_reads_the_visit_stamp_without_writing_it()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var log = Substitute.For<IAccessLogService>();

        await Build(ctx, log: log).GetAsync(nameof(Person), "p1", Leader());

        await log.DidNotReceiveWithAnyArgs().LogViewAsync(default!, default!, default);
    }

    [Fact]
    public async Task Urgency_is_empty_for_types_without_rules()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        Assert.Empty(await Build(ctx).GetAsync("Faction", "p1", Leader()));
    }

    private static async Task SeedOperationAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Operations.Add(new Operation
        {
            Id = "o1", Title = "Nachtschicht", CaseNumber = "OP-1", Status = OperationStatus.Planned, Start = Now.AddHours(5),
        });
        db.Followups.Add(new Followup { EntityType = nameof(Operation), EntityId = "o1", DueAt = Now.AddDays(-1), Note = "Bericht" });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Operation), EntityId = "o1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_planned_operation_lists_followups_grounds_start_and_news()
    {
        using var ctx = new SqliteTestContext();
        await SeedOperationAsync(ctx);

        var lines = await Build(ctx, Now.AddDays(-2), [Entry("Notiz")]).GetAsync(nameof(Operation), "o1", Leader());

        Assert.Equal(
            new[] { "Reminder seit gestern fällig", UrgencyRules.LegitimationMissing, UrgencyRules.StartsSoon,
                "Ein neuer Eintrag seit deinem letzten Besuch" },
            lines.Select(l => l.Title));
        Assert.Equal(
            new[] { "wiedervorlagen", "stammdaten", "stammdaten", "historie" }.Select(t => $"/operationen/o1?tab={t}"),
            lines.Select(l => l.Href));
    }

    [Fact]
    public async Task A_partner_reads_no_line_about_internal_matters()
    {
        using var ctx = new SqliteTestContext();
        await SeedOperationAsync(ctx);

        var lines = await Build(ctx, Now.AddDays(-2), [Entry("Notiz")]).GetAsync(nameof(Operation), "o1", Partner());

        // released record, followups themselves not released
        Assert.Equal("/operationen/o1?tab=historie", Assert.Single(lines).Href);
    }

    [Fact]
    public async Task An_operation_costs_a_handful_of_queries()
    {
        using var ctx = new SqliteTestContext();
        await SeedOperationAsync(ctx);
        var counter = new QueryCounter();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var policy = new PartnerVisibilityPolicyService(ctx.Factory, new PartnerUnitService(ctx.Factory, cache), cache,
            new PartnerReleaseGeneration());
        var service = new RecordUrgencyService(counter.FactoryFor(ctx), policy, Substitute.For<IAccessLogService>(),
            Substitute.For<ITimelineService>(), Substitute.For<IPublicWantedService>());

        var lines = await service.GetWithNewsAsync(nameof(Operation), "o1", Leader(), null);

        Assert.Equal(3, lines.Count);
        // visibility, follow-ups, grounds and start
        Assert.InRange(counter.Commands, 2, 5);
    }
}
