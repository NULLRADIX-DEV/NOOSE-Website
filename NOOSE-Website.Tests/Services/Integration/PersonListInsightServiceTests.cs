using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the people list, under the viewer's rights.</summary>
public sealed class PersonListInsightServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee).AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static IRecencyService Recency()
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        return recency;
    }

    private static PersonService People(IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory)
    {
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(),
            threat, Substitute.For<INotificationService>(),
            Substitute.For<IPublicWantedService>(), Recency(), new InlineThreatScoreQueue(threat), new SapGrantService(factory));
    }

    private static PersonListInsightService Build(IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory,
        IPartnerVisibilityPolicyService? policy = null)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        policy ??= new PartnerVisibilityPolicyService(factory, new PartnerUnitService(factory, cache), cache,
            new PartnerReleaseGeneration());
        return new PersonListInsightService(factory, People(factory), policy, Recency(), cache);
    }

    private static Person P(string id, string name, Action<Person>? configure = null)
        => Seed.Person(id, name, p =>
        {
            p.CreatedAt = Now.AddDays(-3);
            configure?.Invoke(p);
        });

    // p1 carries everything, p2 is classified, p3 is flown, p4 archived
    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent("lead"));
        db.People.AddRange(
            P("p1", "Alpha", p =>
            {
                p.Classification = Classification.SuspicionCase;
                p.KeeperId = "lead";
                p.IsWanted = true;
                p.Description = "Fährt nachts Kurier. Mehr steht in den Doks.";
                p.Look = """{"bart":"voll","haar":"kurz"}""";
            }),
            P("p2", "Bravo", p =>
            {
                p.SecrecyLevel = DocumentClassification.Leadership;
                p.IsWanted = true;
                p.Description = "Geheim.";
            }),
            P("p3", "Charlie", p =>
            {
                p.Classification = Classification.ReviewCase;
                p.LifeStatus = LifeStatus.Fugitive;
                p.CreatedAt = Now.AddDays(-200);
            }),
            P("p4", "Delta", p => p.IsArchived = true));
        db.Factions.AddRange(
            Seed.Faction("f1", "Ballas"),
            Seed.Faction("f2", "Geheimbund", f => f.SecrecyLevel = DocumentClassification.Leadership));
        db.FactionMembers.AddRange(
            new FactionMember { FactionId = "f1", PersonId = "p1" },
            new FactionMember { FactionId = "f2", PersonId = "p3" });
        db.Observations.AddRange(
            new Observation { Id = "o1", PersonId = "p1", Start = Now.AddDays(-10), Location = "Davis" },
            new Observation { Id = "o2", PersonId = "p1", Start = Now.AddDays(-1), Location = "Elysian Island" });
        db.Followups.Add(new Followup { EntityType = nameof(Person), EntityId = "p1", DueAt = Now.AddDays(-1) });
        db.PartnerShares.AddRange(
            new PartnerShare { EntityType = nameof(Person), EntityId = "p1", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(Person), EntityId = "p2", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    private static readonly string[] Ids = ["p1", "p2", "p3", "p4"];

    [Fact]
    public async Task Counts_equal_the_filtered_list_for_each_preset()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var people = People(ctx.Factory);

        foreach (var scope in new[] { Leader(), Junior(), Partner() })
        {
            var counts = await Build(ctx.Factory).GetPresetCountsAsync(scope);
            var presets = PersonListPresets.For(scope.IsPartner);

            Assert.Equal(presets.Select(p => p.Key).Order(), counts.Keys.Order());
            foreach (var preset in presets)
            {
                var page = await people.GetPageAsync(preset.Filter.Query(PersonListOrders.FirstRequest(), scope.MeId), scope);
                Assert.Equal(page.Total, counts[preset.Key]);
            }
        }
    }

    [Fact]
    public async Task Counts_and_extras_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx.Factory);

        var leader = await service.GetPresetCountsAsync(Leader());
        Assert.Equal(3, leader["alle"]);
        Assert.Equal(2, leader["fahndung"]);
        var all = await service.GetExtrasAsync(Ids, Leader());
        Assert.Equal(4, all.Count);
        Assert.Equal("Geheimbund", all["p3"].Group);
        Assert.Equal("Codename-lead", all["p1"].Keeper);
        Assert.Equal("lead", all["p1"].KeeperId);
        Assert.Equal("Wiedervorlage seit gestern fällig", all["p1"].Urgent);

        var junior = await service.GetPresetCountsAsync(Junior());
        Assert.Equal(2, junior["alle"]);
        Assert.Equal(1, junior["fahndung"]);
        var own = await service.GetExtrasAsync(Ids, Junior());
        Assert.DoesNotContain("p2", own.Keys);
        Assert.Null(own["p3"].Group);

        var partner = await service.GetPresetCountsAsync(Partner());
        Assert.Equal(1, partner["alle"]);
        Assert.DoesNotContain("meine", partner.Keys);
        Assert.DoesNotContain("ohne", partner.Keys);
        Assert.DoesNotContain("fahndung", partner.Keys);
        var shared = Assert.Single(await service.GetExtrasAsync(Ids, Partner()));
        Assert.Equal("p1", shared.Key);
        Assert.Null(shared.Value.Keeper);
        Assert.Null(shared.Value.KeeperId);
        Assert.Null(shared.Value.Urgent);
        // faction and sighting are not released
        Assert.Null(shared.Value.Group);
        Assert.DoesNotContain("gesehen", shared.Value.Seen);
    }

    [Fact]
    public async Task Partner_rows_leave_out_sections_their_unit_hides()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["p1"] = new HashSet<string>() });

        var row = (await Build(ctx.Factory, policy).GetExtrasAsync(Ids, Partner()))["p1"];

        Assert.Null(row.Summary);
        Assert.Null(row.Look);
        Assert.Null(row.Group);
        Assert.False(row.Wanted);
    }

    [Fact]
    public async Task Seen_uses_the_latest_observation_then_the_last_change()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var rows = await Build(ctx.Factory).GetExtrasAsync(Ids, Leader());

        Assert.Equal("Gestern auf Elysian Island gesehen", rows["p1"].Seen);
        Assert.Equal("Vor drei Tagen geändert", rows["p4"].Seen);
    }

    [Fact]
    public async Task Extras_take_one_query_per_kind_for_fifty_rows()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 50; i++)
            {
                db.People.Add(P($"n{i}", $"Person {i}"));
                db.Observations.Add(new Observation { PersonId = $"n{i}", Start = Now.AddDays(-1) });
            }
            await db.SaveChangesAsync();
        }
        var counter = new QueryCounter();
        var service = Build(counter.FactoryFor(ctx));

        await service.GetExtrasAsync(["n0"], Leader());
        var one = counter.Commands;
        counter.Reset();
        var rows = await service.GetExtrasAsync(Enumerable.Range(0, 50).Select(i => $"n{i}").ToList(), Leader());

        Assert.Equal(50, rows.Count);
        Assert.Equal(one, counter.Commands);
        // people, affiliations (3), sightings, orders, follow-ups
        Assert.Equal(7, counter.Commands);
    }
}
