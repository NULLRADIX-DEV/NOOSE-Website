using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Dashboard sections load on their own, in parallel, and fail alone.</summary>
public sealed class DashboardLoaderTests
{
    private static readonly DashboardDistributions _distributions = new([], [], [], []);

    private sealed class Rig
    {
        public IDashboardService Dashboard { get; } = Substitute.For<IDashboardService>();
        public IGlobalChronikService Chronik { get; } = Substitute.For<IGlobalChronikService>();
        public IFollowupService Followups { get; } = Substitute.For<IFollowupService>();
        public IThreatTrendService Trends { get; } = Substitute.For<IThreatTrendService>();
        public IPartnerVisibilityPolicyService PartnerPolicy { get; } = Substitute.For<IPartnerVisibilityPolicyService>();
        public IPartnerAgencyProfileService PartnerProfiles { get; } = Substitute.For<IPartnerAgencyProfileService>();
        public IInvestigationService Investigations { get; } = Substitute.For<IInvestigationService>();
        public IWarrantService Warrants { get; } = Substitute.For<IWarrantService>();
        public ConcurrentQueue<DashboardSection> Ready { get; } = new();
        public ILogger<DashboardLoader> Logger { get; } = Substitute.For<ILogger<DashboardLoader>>();

        public Rig()
        {
            Dashboard.GetPersonalRequestCountsAsync(default, default).ReturnsForAnyArgs(new PersonalRequestCounts(1, 2));
            Dashboard.GetDistributionsAsync(default, default, default).ReturnsForAnyArgs(_distributions);
            Dashboard.GetUpdateNeedAsync(default, default, default).ReturnsForAnyArgs(new List<DashboardStaleRecord>());
            Dashboard.GetFactionsByHazardAsync(default, default).ReturnsForAnyArgs(
                new List<DashboardFactionHazard> { new("f1", "Fraktion", "F-1", "/fraktionen/f1", HazardLevel.High) });
            Dashboard.GetPeopleByHazardAsync(default, default).ReturnsForAnyArgs(
                new List<DashboardFactionHazard> { new("p1", "Person", "P-1", "/personen/p1", HazardLevel.High) });
            Dashboard.GetInventoryAsync(default, default).ReturnsForAnyArgs(Array.Empty<InventoryCell>());
            Dashboard.GetPulseAsync(default, default).ReturnsForAnyArgs(new DashboardPulse(true, []));
            Chronik.GetRecentAsync(default, default!, default).ReturnsForAnyArgs(Array.Empty<ChronikEvent>());
            Followups.GetMineUntilAsync(default!, default, default).ReturnsForAnyArgs(new List<FollowupDashboardItem>());
            Trends.GetSparklinesAsync(default!, default!, default, default).ReturnsForAnyArgs(
                new Dictionary<string, IReadOnlyList<int>>());
            PartnerPolicy.GetAllowedTypesAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);
            PartnerProfiles.GetFeaturesAsync(default!, default).ReturnsForAnyArgs(PartnerFeature.None);
            Investigations.GetListAsync(default!, default, default, default).ReturnsForAnyArgs(new List<InvestigationListItem>());
            Warrants.GetToSignAsync(default!, default).ReturnsForAnyArgs(new List<WarrantView>());
        }

        public DashboardLoader Build()
        {
            var loader = new DashboardLoader(Dashboard, Chronik, Followups, Trends,
                PartnerPolicy, PartnerProfiles, Investigations, Warrants, Logger, DbFanOutGate.Unbounded);
            loader.SectionReady += Ready.Enqueue;
            return loader;
        }
    }

    private static ClaimsPrincipal Internal() => ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).Build();

    private static async Task UntilAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, "condition not reached in time");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Sections_load_independently()
    {
        var rig = new Rig();
        var hang = new TaskCompletionSource<IReadOnlyList<ChronikEvent>>();
        rig.Chronik.GetRecentAsync(default, default!, default).ReturnsForAnyArgs(hang.Task);
        var loader = rig.Build();

        var load = loader.LoadAsync(Internal(), CancellationToken.None);
        await UntilAsync(() => rig.Ready.Count >= 8);

        Assert.DoesNotContain(DashboardSection.Chronicle, rig.Ready);
        Assert.False(load.IsCompleted);
        Assert.NotNull(loader.Snapshot.Distributions);
        Assert.Null(loader.Snapshot.Chronicle);
        Assert.False(loader.Snapshot.IsComplete);

        hang.SetResult(Array.Empty<ChronikEvent>());
        await load;

        Assert.Contains(DashboardSection.Chronicle, rig.Ready);
        Assert.NotNull(loader.Snapshot.Chronicle);
        Assert.True(loader.Snapshot.IsComplete);
        Assert.Equal(9, rig.Ready.Count);
    }

    [Fact]
    public async Task A_failing_section_does_not_block_the_rest()
    {
        var rig = new Rig();
        rig.Dashboard.GetUpdateNeedAsync(default, default, default)
            .ReturnsForAnyArgs<List<DashboardStaleRecord>>(_ => throw new InvalidOperationException("boom"));
        var loader = rig.Build();

        await loader.LoadAsync(Internal(), CancellationToken.None);

        var snapshot = loader.Snapshot;
        Assert.True(snapshot.IsFailed(DashboardSection.UpdateNeed));
        Assert.Null(snapshot.UpdateNeed);
        Assert.NotNull(snapshot.Distributions);
        Assert.NotNull(snapshot.FactionHazards);
        Assert.NotNull(snapshot.FactionTrends);
        Assert.True(snapshot.IsComplete);
        Assert.Equal(9, rig.Ready.Count);
    }

    [Fact]
    public async Task A_failing_inventory_keeps_the_pulse_and_the_tiles()
    {
        var rig = new Rig();
        rig.Dashboard.GetInventoryAsync(default, default)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<InventoryCell>>(new InvalidOperationException("boom")));
        var loader = rig.Build();

        await loader.LoadAsync(Internal(), CancellationToken.None);

        var snapshot = loader.Snapshot;
        Assert.True(snapshot.IsFailed(DashboardSection.Inventory));
        Assert.Null(snapshot.Inventory);
        Assert.NotNull(snapshot.Pulse);
        Assert.NotNull(snapshot.Distributions);
        Assert.True(snapshot.IsComplete);
    }

    [Fact]
    public async Task Loader_starts_all_sections_before_any_finishes()
    {
        var rig = new Rig();
        var gate = new TaskCompletionSource();
        var running = 0;
        var started = 0;
        var peak = 0;

        async Task<T> Gated<T>(T value)
        {
            Interlocked.Increment(ref started);
            var now = Interlocked.Increment(ref running);
            int seen;
            while (now > (seen = Volatile.Read(ref peak)) && Interlocked.CompareExchange(ref peak, now, seen) != seen)
            {
            }
            await gate.Task;
            Interlocked.Decrement(ref running);
            return value;
        }

        rig.Dashboard.GetDistributionsAsync(default, default, default).ReturnsForAnyArgs(_ => Gated(_distributions));
        rig.Dashboard.GetUpdateNeedAsync(default, default, default).ReturnsForAnyArgs(_ => Gated(new List<DashboardStaleRecord>()));
        rig.Dashboard.GetFactionsByHazardAsync(default, default).ReturnsForAnyArgs(_ => Gated(new List<DashboardFactionHazard>()));
        rig.Dashboard.GetPeopleByHazardAsync(default, default).ReturnsForAnyArgs(_ => Gated(new List<DashboardFactionHazard>()));
        rig.Dashboard.GetInventoryAsync(default, default).ReturnsForAnyArgs(_ => Gated<IReadOnlyList<InventoryCell>>([]));
        rig.Dashboard.GetPulseAsync(default, default).ReturnsForAnyArgs(_ => Gated(new DashboardPulse(true, [])));
        rig.Chronik.GetRecentAsync(default, default!, default).ReturnsForAnyArgs(_ => Gated<IReadOnlyList<ChronikEvent>>([]));
        rig.Followups.GetMineUntilAsync(default!, default, default).ReturnsForAnyArgs(_ => Gated(new List<FollowupDashboardItem>()));
        var loader = rig.Build();

        var load = loader.LoadAsync(Internal(), CancellationToken.None);
        await UntilAsync(() => Volatile.Read(ref started) == 8);

        Assert.True(Volatile.Read(ref peak) > 1);
        Assert.Empty(rig.Ready);

        gate.SetResult();
        await load;
        Assert.Equal(8, Volatile.Read(ref peak));
        Assert.True(loader.Snapshot.IsComplete);
    }

    [Fact]
    public async Task Loader_for_partner_loads_only_partner_sections()
    {
        var rig = new Rig();
        var loader = rig.Build();
        var partner = ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();

        await loader.LoadAsync(partner, CancellationToken.None);

        Assert.Equal(
            new[] { DashboardSection.PartnerEntries, DashboardSection.ToSign, DashboardSection.MyInvestigations }.Order(),
            rig.Ready.Order());
        Assert.True(loader.Snapshot.IsComplete);
        Assert.NotNull(loader.Snapshot.PartnerEntries);
        Assert.NotNull(loader.Snapshot.ToSign);
        Assert.NotNull(loader.Snapshot.MyInvestigations);

        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetMetricsAsync(default, default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetDistributionsAsync(default, default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetUpdateNeedAsync(default, default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetFactionsByHazardAsync(default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetPeopleByHazardAsync(default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetInventoryAsync(default, default);
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetPulseAsync(default, default);
        await rig.Chronik.DidNotReceiveWithAnyArgs().GetRecentAsync(default, default!, default);
        await rig.Followups.DidNotReceiveWithAnyArgs().GetMineUntilAsync(default!, default, default);
        await rig.Trends.DidNotReceiveWithAnyArgs().GetSparklinesAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Personal_counts_load_once_and_no_figures_are_read()
    {
        var rig = new Rig();
        var loader = rig.Build();

        await loader.LoadAsync(Internal(), CancellationToken.None);

        await UntilAsync(() => rig.Dashboard.ReceivedCalls().Any(c => c.GetMethodInfo().Name == nameof(IDashboardService.GetPersonalRequestCountsAsync)));
        await rig.Dashboard.Received(1).GetPersonalRequestCountsAsync(Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
        await rig.Dashboard.DidNotReceiveWithAnyArgs().GetMetricsAsync(default, default, default);
        await rig.Dashboard.Received(1).GetDistributionsAsync(Arg.Any<ViewerScope>(),
            Arg.Is<Task<PersonalRequestCounts>?>(t => t != null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Personal_counts_start_off_the_caller_context()
    {
        var rig = new Rig();
        SynchronizationContext? seen = null;
        var started = new ManualResetEventSlim();
        rig.Dashboard.GetPersonalRequestCountsAsync(default, default).ReturnsForAnyArgs(_ =>
        {
            seen = SynchronizationContext.Current;
            started.Set();
            return Task.FromResult(new PersonalRequestCounts(1, 2));
        });
        var loader = rig.Build();
        var caller = new SynchronizationContext();
        var before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(caller);
        try
        {
            await loader.LoadAsync(Internal(), CancellationToken.None);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }

        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
        Assert.Null(seen);
    }

    [Fact]
    public async Task One_failed_hazard_list_keeps_the_trends_of_the_other()
    {
        var rig = new Rig();
        rig.Dashboard.GetFactionsByHazardAsync(default, default)
            .ReturnsForAnyArgs<List<DashboardFactionHazard>>(_ => throw new InvalidOperationException("boom"));
        var loader = rig.Build();

        await loader.LoadAsync(Internal(), CancellationToken.None);

        var snapshot = loader.Snapshot;
        Assert.True(snapshot.IsFailed(DashboardSection.FactionHazards));
        Assert.False(snapshot.IsFailed(DashboardSection.Sparklines));
        Assert.Null(snapshot.FactionTrends);
        Assert.NotNull(snapshot.PeopleTrends);
    }

    [Fact]
    public async Task Both_hazard_lists_failing_fails_the_sparklines()
    {
        var rig = new Rig();
        rig.Dashboard.GetFactionsByHazardAsync(default, default)
            .ReturnsForAnyArgs<List<DashboardFactionHazard>>(_ => throw new InvalidOperationException("boom"));
        rig.Dashboard.GetPeopleByHazardAsync(default, default)
            .ReturnsForAnyArgs<List<DashboardFactionHazard>>(_ => throw new InvalidOperationException("boom"));
        var loader = rig.Build();

        await loader.LoadAsync(Internal(), CancellationToken.None);

        Assert.True(loader.Snapshot.IsFailed(DashboardSection.Sparklines));
    }

    [Fact]
    public async Task Cancelled_load_marks_nothing_failed()
    {
        var rig = new Rig();
        var hang = new TaskCompletionSource<IReadOnlyList<ChronikEvent>>();
        rig.Chronik.GetRecentAsync(default, default!, default).ReturnsForAnyArgs(hang.Task);
        var loader = rig.Build();
        using var cts = new CancellationTokenSource();

        var load = loader.LoadAsync(Internal(), cts.Token);
        await UntilAsync(() => rig.Ready.Count >= 8);
        cts.Cancel();
        hang.SetCanceled(cts.Token);
        await load;

        Assert.False(loader.Snapshot.IsFailed(DashboardSection.Chronicle));
        Assert.False(loader.Snapshot.IsComplete);
    }
}
