using NOOSE_Website.Models.Dashboard;

namespace NOOSE_Website.Services;

/// <summary>Dashboard data: metrics tiles and recent activity feed.</summary>
public interface IDashboardService
{
    /// <summary>Metrics for the four tiles; pass the viewer's counts to share one load with the distributions.</summary>
    Task<DashboardMetrics> GetMetricsAsync(ViewerScope scope, Task<PersonalRequestCounts>? requestCounts = null,
        CancellationToken cancellationToken = default);

    /// <summary>The viewer's own open taskforce requests and promotions, never cached.</summary>
    Task<PersonalRequestCounts> GetPersonalRequestCountsAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Stale records needing update, oldest first.</summary>
    Task<List<DashboardStaleRecord>> GetUpdateNeedAsync(ViewerScope scope, int max = 30, CancellationToken cancellationToken = default);

    /// <summary>Factions sorted by hazard descending.</summary>
    Task<List<DashboardFactionHazard>> GetFactionsByHazardAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>People sorted by hazard score descending.</summary>
    Task<List<DashboardFactionHazard>> GetPeopleByHazardAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Visible records counted by their traits; empty for outsiders.</summary>
    Task<IReadOnlyList<InventoryCell>> GetInventoryAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Changes per day; the viewer's own ones without leadership.</summary>
    Task<DashboardPulse> GetPulseAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Four distribution charts for the dashboard.</summary>
    Task<DashboardDistributions> GetDistributionsAsync(ViewerScope scope, Task<PersonalRequestCounts>? requestCounts = null,
        CancellationToken cancellationToken = default);
}
