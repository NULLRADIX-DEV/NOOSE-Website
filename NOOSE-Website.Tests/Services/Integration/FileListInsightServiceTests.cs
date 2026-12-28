using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the case and route lists, under the viewer's rights.</summary>
public sealed class FileListInsightServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee).AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static FileListInsightService Build(Microsoft.EntityFrameworkCore.IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory,
        IPartnerVisibilityPolicyService? policy = null)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        policy ??= new PartnerVisibilityPolicyService(factory, new PartnerUnitService(factory, cache), cache,
            new PartnerReleaseGeneration());
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new RecencySettings(30, 90, false));
        return new FileListInsightService(factory, policy, recency, cache);
    }

    private static Case C(string id, DocumentClassification level = default)
        => new() { Id = id, CaseNumber = $"V-{id}", Title = $"Vorgang {id}", SecrecyLevel = level, CreatedAt = Now.AddDays(-3) };

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        var first = C("c1");
        first.Description = "Waffen im Hafen. Mehr folgt.";
        db.Cases.AddRange(first, C("c2", DocumentClassification.Leadership));
        db.DrugRoutes.Add(new DrugRoute { Id = "r1", CaseNumber = "R-1", Designation = "Route", Description = "Per Boot. Mehr folgt." });
        db.DrugRouteStations.AddRange(
            new DrugRouteStation { DrugRouteId = "r1", Location = "Lager", SortOrder = 2 },
            new DrugRouteStation { DrugRouteId = "r1", Location = "Steg", SortOrder = 1 });
        db.Followups.Add(new Followup { EntityType = nameof(Case), EntityId = "c1", DueAt = Now.AddDays(-1) });
        db.Jobs.Add(new Job { Id = "j1", CaseNumber = "A-1", Title = "Offen", Status = JobStatus.Open, DueDate = Now.AddDays(-1) });
        db.Links.Add(new Link { SourceType = nameof(Job), SourceId = "j1", TargetType = nameof(DrugRoute), TargetId = "r1" });
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = "c1", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Counts_and_rows_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx.Factory);

        Assert.Equal(2, (await service.GetPresetCountsAsync(nameof(Case), Leader()))["alle"]);
        Assert.Equal(1, (await service.GetPresetCountsAsync(nameof(Case), Junior()))["alle"]);
        Assert.Equal(1, (await service.GetPresetCountsAsync(nameof(DrugRoute), Leader()))["alle"]);

        var cases = await service.GetExtrasAsync(nameof(Case), ["c1", "c2"], Leader());
        Assert.Equal("Waffen im Hafen.", cases["c1"].Summary);
        Assert.Equal("Wiedervorlage seit gestern fällig", cases["c1"].Urgent);
        Assert.DoesNotContain("c2", (await service.GetExtrasAsync(nameof(Case), ["c1", "c2"], Junior())).Keys);

        var route = (await service.GetExtrasAsync(nameof(DrugRoute), ["r1"], Leader()))["r1"];
        Assert.Equal("Per Boot.", route.Summary);
        Assert.Equal("Aufgabe seit gestern fällig", route.Urgent);
        Assert.Equal(new[] { "Steg", "Lager" }, route.Stations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Partner_rows_carry_text_only_with_the_section_and_nothing_internal(bool shown)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        IReadOnlySet<string> tabs = shown ? new HashSet<string> { "stammdaten" } : new HashSet<string>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["c1"] = tabs });

        var row = Assert.Single(await Build(ctx.Factory, policy).GetExtrasAsync(nameof(Case), ["c1", "c2"], Partner())).Value;

        Assert.Equal(shown ? "Waffen im Hafen." : null, row.Summary);
        Assert.Null(row.Lead);
        Assert.Empty(row.Leads);
        Assert.Null(row.Urgent);
        Assert.Empty(row.Stations);
    }

    [Fact]
    public async Task Extras_take_no_query_per_row()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 50; i++)
            {
                db.Cases.Add(C($"n{i}"));
            }
            await db.SaveChangesAsync();
        }
        var counter = new QueryCounter();
        var service = Build(counter.FactoryFor(ctx));

        await service.GetExtrasAsync(nameof(Case), ["n0"], Leader());
        var one = counter.Commands;
        counter.Reset();
        var rows = await service.GetExtrasAsync(nameof(Case), Enumerable.Range(0, 50).Select(i => $"n{i}").ToList(), Leader());

        Assert.Equal(50, rows.Count);
        Assert.Equal(one, counter.Commands);
        // records, leads, follow-ups, tasks
        Assert.InRange(counter.Commands, 1, 4);
    }
}
