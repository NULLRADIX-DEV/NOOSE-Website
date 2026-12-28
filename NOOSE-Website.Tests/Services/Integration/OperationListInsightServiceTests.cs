using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Counts and row details of the operation list, under the viewer's rights.</summary>
public sealed class OperationListInsightServiceTests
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

    private static OperationService Operations(IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory)
        => new(factory, Substitute.For<ICaseNumberService>(), Substitute.For<IProfileSuggestionService>(),
            Substitute.For<INotificationService>(), Recency(), new MemoryCache(new MemoryCacheOptions()),
            new SapGrantService(factory));

    private static OperationListInsightService Build(IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory,
        IPartnerVisibilityPolicyService? policy = null)
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        policy ??= new PartnerVisibilityPolicyService(factory, new PartnerUnitService(factory, cache), cache,
            new PartnerReleaseGeneration());
        return new OperationListInsightService(factory, policy, Recency(), cache);
    }

    private static Operation O(string id, OperationStatus status, Action<Operation>? configure = null)
    {
        var operation = new Operation
        {
            Id = id,
            Title = $"Einsatz {id}",
            CaseNumber = $"FIB-OP-2026-{id}",
            Status = status,
            CreatedAt = Now.AddDays(-3),
        };
        configure?.Invoke(operation);
        return operation;
    }

    // o1 planned without grounds, o2 running with a due follow-up, o3 classified, o4 archived, o5 starting soon
    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("lead"), Seed.Agent("a2"));
        db.Operations.AddRange(
            O("o1", OperationStatus.Planned, o =>
            {
                o.Expiry = "Zugriff auf die Halle. Mehr folgt.";
                o.Location = "Elysian Island";
                o.Start = Now.AddDays(2);
            }),
            O("o2", OperationStatus.Running, o => o.Start = Now.AddDays(-5)),
            O("o3", OperationStatus.Completed, o =>
            {
                o.SecrecyLevel = DocumentClassification.Leadership;
                o.Result = "Geheim.";
            }),
            O("o4", OperationStatus.Completed, o => o.IsArchived = true),
            O("o5", OperationStatus.Planned, o =>
            {
                o.Legitimation = "Haftbefehl.";
                o.Start = Now.AddHours(6);
            }));
        db.OperationAgents.AddRange(
            new OperationAgent { OperationId = "o1", AgentId = "lead", IsInvestigationLead = true },
            new OperationAgent { OperationId = "o1", AgentId = "a2" },
            new OperationAgent { OperationId = "o2", AgentId = "lead" });
        db.Followups.Add(new Followup { EntityType = nameof(Operation), EntityId = "o2", DueAt = Now.AddDays(-1) });
        db.PartnerShares.AddRange(
            new PartnerShare { EntityType = nameof(Operation), EntityId = "o1", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(Operation), EntityId = "o3", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    private static readonly string[] Ids = ["o1", "o2", "o3", "o4", "o5"];

    [Fact]
    public async Task Counts_equal_the_filtered_list_for_each_preset()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var operations = Operations(ctx.Factory);

        foreach (var scope in new[] { Leader(), Junior(), Partner() })
        {
            var counts = await Build(ctx.Factory).GetPresetCountsAsync(scope);
            var presets = OperationListPresets.For(scope.IsPartner);

            Assert.Equal(presets.Select(p => p.Key).Order(), counts.Keys.Order());
            foreach (var preset in presets)
            {
                var page = await operations.GetPageAsync(preset.Filter.Query(OperationListOrders.FirstRequest(), scope.MeId), scope);
                Assert.Equal(page.Total, counts[preset.Key]);
            }
        }
    }

    [Fact]
    public async Task The_list_puts_planned_and_running_first()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var operations = Operations(ctx.Factory);

        foreach (var order in OperationListOrders.All)
        {
            var request = new ListRequest(0, 50, OperationListOrders.Sorts(order.Key), string.Empty);
            var page = await operations.GetPageAsync(new OperationListFilter().Query(request, "lead"), Leader());

            Assert.Equal(["o3"], page.Items.Skip(3).Select(o => o.Id));
        }
    }

    [Fact]
    public async Task Counts_and_extras_hide_what_the_viewer_may_not_see()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var service = Build(ctx.Factory);

        var leader = await service.GetPresetCountsAsync(Leader());
        Assert.Equal(4, leader["alle"]);
        Assert.Equal(3, leader["laeuft"]);
        Assert.Equal(2, leader["meine"]);
        var all = await service.GetExtrasAsync(Ids, Leader());
        Assert.Equal("Zugriff auf die Halle.", all["o1"].Summary);
        Assert.Equal("Codename-lead", all["o1"].Lead);
        Assert.Equal("lead", Assert.Single(all["o1"].Leads).Id);
        Assert.Equal(2, all["o1"].Agents);
        Assert.Equal(UrgencyRules.LegitimationMissing, all["o1"].Urgent);
        Assert.Equal("Wiedervorlage seit gestern fällig", all["o2"].Urgent);
        Assert.Equal(UrgencyRules.StartsSoon, all["o5"].Urgent);

        var junior = await service.GetPresetCountsAsync(Junior());
        Assert.Equal(3, junior["alle"]);
        Assert.Equal(0, junior["fertig"]);
        Assert.DoesNotContain("o3", (await service.GetExtrasAsync(Ids, Junior())).Keys);

        var partner = await service.GetPresetCountsAsync(Partner());
        Assert.Equal(1, partner["alle"]);
        Assert.DoesNotContain("meine", partner.Keys);
        var shared = Assert.Single(await service.GetExtrasAsync(Ids, Partner()));
        Assert.Equal("o1", shared.Key);
        Assert.Null(shared.Value.Lead);
        Assert.Empty(shared.Value.Leads);
        Assert.Equal(0, shared.Value.Agents);
        Assert.Null(shared.Value.Urgent);
    }

    // the unit shows the master data or nothing of it
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Partner_rows_carry_text_and_place_only_with_the_master_data(bool shown)
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var policy = Substitute.For<IPartnerVisibilityPolicyService>();
        IReadOnlySet<string> tabs = shown ? new HashSet<string> { "stammdaten" } : new HashSet<string>();
        policy.GetVisibleTabsManyAsync(default, default, default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, IReadOnlySet<string>?> { ["o1"] = tabs });

        var row = (await Build(ctx.Factory, policy).GetExtrasAsync(Ids, Partner()))["o1"];

        Assert.Equal(shown ? "Zugriff auf die Halle." : null, row.Summary);
        Assert.Equal(shown ? "Elysian Island" : null, row.Place);

        // neither the list nor its export finds by place, whatever the unit shows
        var operations = Operations(ctx.Factory);
        var query = new OperationListFilter().Query(new ListRequest(0, 50, [], "Elysian"), "partner");
        Assert.Empty((await operations.GetPageAsync(query, Partner())).Items);
        Assert.Empty(await operations.GetExportAsync(query, Partner()));
        Assert.Equal(["o1"], (await operations.GetPageAsync(query, Leader())).Items.Select(o => o.Id));
        Assert.Equal("Elysian Island", (await Build(ctx.Factory).GetExtrasAsync(Ids, Leader()))["o1"].Place);
    }

    [Fact]
    public async Task Extras_take_one_query_per_kind_for_fifty_rows()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("lead"));
            for (var i = 0; i < 50; i++)
            {
                db.Operations.Add(O($"n{i}", OperationStatus.Running));
                db.OperationAgents.Add(new OperationAgent { OperationId = $"n{i}", AgentId = "lead" });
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
        // operations, agents, follow-ups
        Assert.Equal(3, counter.Commands);
    }
}
