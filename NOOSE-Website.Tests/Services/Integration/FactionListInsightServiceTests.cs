using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the faction list, under the viewer's rights.</summary>
public sealed class FactionListInsightServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee).AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static FactionListInsightService Build(Microsoft.EntityFrameworkCore.IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory,
        IPartnerVisibilityPolicyService? policy = null)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        policy ??= new PartnerVisibilityPolicyService(factory, new PartnerUnitService(factory, cache), cache,
            new PartnerReleaseGeneration());
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new RecencySettings(30, 90, false));
        return new FactionListInsightService(factory, policy, recency, new ThreatTrendService(factory), cache);
    }

    private static Faction F(string id, Action<Faction>? configure = null)
        => Seed.Faction(id, $"Fraktion {id}", f =>
        {
            f.CaseNumber = $"FIB-F-{id}";
            f.CreatedAt = Now.AddDays(-3);
            configure?.Invoke(f);
        });

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.People.Add(Seed.Person("p1", "Carlos"));
        db.Factions.AddRange(
            F("f1", f => { f.Description = "Alte Bande. Mehr folgt."; f.IsBadFaction = true; }),
            F("f2", f => f.SecrecyLevel = DocumentClassification.Leadership),
            F("f3", f => f.IsArchived = true));
        db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1", IsLead = true });
        db.Followups.Add(new Followup { EntityType = nameof(Faction), EntityId = "f1", DueAt = Now.AddDays(-1) });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = "f1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    private static readonly string[] Ids = ["f1", "f2", "f3"];

    [Fact]
    public async Task Counts_and_extras_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx.Factory);

        var leader = await service.GetPresetCountsAsync(Leader());
        Assert.Equal(2, leader["alle"]);
        Assert.Equal(1, leader["badfrak"]);
        Assert.Equal(1, leader["archiv"]);
        var rows = await service.GetExtrasAsync(Ids, Leader());
        Assert.Equal("Alte Bande.", rows["f1"].Summary);
        Assert.Equal("Carlos", rows["f1"].Lead);
        Assert.Equal("Wiedervorlage seit gestern fällig", rows["f1"].Urgent);

        Assert.DoesNotContain("f2", (await service.GetExtrasAsync(Ids, Junior())).Keys);
        Assert.Equal(1, (await service.GetPresetCountsAsync(Junior()))["alle"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Partner_rows_carry_text_and_leaders_only_with_their_sections(bool shown)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        IReadOnlySet<string> tabs = shown ? new HashSet<string> { "stammdaten", "mitglieder" } : new HashSet<string>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["f1"] = tabs });

        var row = Assert.Single(await Build(ctx.Factory, policy).GetExtrasAsync(Ids, Partner())).Value;

        Assert.Equal(shown ? "Alte Bande." : null, row.Summary);
        // the person itself is not released
        Assert.Equal(shown ? string.Empty : null, row.Lead);
        Assert.Null(row.Urgent);
        Assert.Null(row.PhotoId);
    }

    [Fact]
    public async Task Extras_take_no_query_per_row()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 50; i++)
            {
                db.Factions.Add(F($"n{i}"));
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
        // factions, leaders, follow-ups, scores
        Assert.InRange(counter.Commands, 1, 4);
    }
}
