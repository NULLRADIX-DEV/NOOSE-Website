using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using Xunit.Abstractions;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The real dashboard queries share the fan-out gate and never wait on themselves.</summary>
public sealed class DashboardFanOutTests(ITestOutputHelper output)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    }

    private static DashboardLoader Loader(SqliteTestContext ctx, DbFanOutGate gate)
    {
        var requests = Substitute.For<IRequestService>();
        requests.GetOpenCountAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(0);
        var recency = Substitute.For<IRecencyService>();
        var settings = new RecencySettings(10, 30, false);
        recency.GetAllSettingsAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<string, RecencySettings>
        {
            [nameof(Person)] = settings,
            [nameof(Faction)] = settings,
            [nameof(PersonGroup)] = settings,
            [nameof(Party)] = settings,
            [nameof(DrugRoute)] = settings,
            [nameof(Operation)] = settings,
            [nameof(Taskforce)] = settings,
            [nameof(Case)] = settings,
        });
        // cache never expires
        var cache = new DashboardCache(new MemoryCache(new MemoryCacheOptions()), new FixedClock());
        var dashboard = new DashboardService(ctx.Factory, requests, recency, cache, gate);
        var chronik = new GlobalChronikService(ctx.Factory, gate);

        var followups = Substitute.For<IFollowupService>();
        followups.GetMineUntilAsync(default!, default, default).ReturnsForAnyArgs(new List<FollowupDashboardItem>());
        var trends = Substitute.For<IThreatTrendService>();
        trends.GetSparklinesAsync(default!, default!, default, default).ReturnsForAnyArgs(
            new Dictionary<string, IReadOnlyList<int>>());
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(default!, default, default(string)!).ReturnsForAnyArgs(AuthorizationResult.Success());
        var investigations = Substitute.For<IInvestigationService>();
        investigations.GetListAsync(default!, default, default, default).ReturnsForAnyArgs(new List<InvestigationListItem>());
        var warrants = Substitute.For<IWarrantService>();
        warrants.GetToSignAsync(default!, default).ReturnsForAnyArgs(new List<WarrantView>());

        return new DashboardLoader(dashboard, chronik, followups, trends, authorization,
            Substitute.For<IPartnerVisibilityPolicyService>(), Substitute.For<IPartnerAgencyProfileService>(),
            investigations, warrants, NullLogger<DashboardLoader>.Instance, gate);
    }

    private static ClaimsPrincipal Director() => ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).Build();

    private static void AllInternalReady(DashboardLoader loader)
    {
        Assert.True(loader.Snapshot.IsComplete);
        Assert.All(Enum.GetValues<DashboardSection>().Where(s => s < DashboardSection.PartnerEntries),
            s => Assert.False(loader.Snapshot.IsFailed(s), $"{s} failed"));
    }

    [Fact]
    public async Task One_slot_still_loads_every_section()
    {
        using var ctx = new SqliteTestContext();
        var gate = new DbFanOutGate(1);
        var loader = Loader(ctx, gate);

        await loader.LoadAsync(Director(), CancellationToken.None).WaitAsync(Limit);

        AllInternalReady(loader);
        Assert.Equal(1, gate.Peak);
    }

    [Fact]
    public async Task A_warm_dashboard_opens_fewer_connections()
    {
        using var ctx = new SqliteTestContext();
        // serial, shared connection
        var gate = new DbFanOutGate(1);
        var loader = Loader(ctx, gate);

        await loader.LoadAsync(Director(), CancellationToken.None).WaitAsync(Limit);
        AllInternalReady(loader);
        var cold = gate.Entered;
        await loader.LoadAsync(Director(), CancellationToken.None).WaitAsync(Limit);
        AllInternalReady(loader);
        var warm = gate.Entered - cold;

        output.WriteLine($"cold {cold}, warm {warm}");
        Assert.Equal(22, cold);
        Assert.Equal(11, warm);
        Assert.True(cold <= DbFanOutGate.DefaultSlots, "a cold dashboard no longer fits the gate");
    }
}
