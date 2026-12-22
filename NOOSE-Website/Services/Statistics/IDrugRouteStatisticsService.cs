using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <summary>Compares the active routes by their sightings.</summary>
public interface IDrugRouteStatisticsService
{
    /// <summary>Only routes the viewer may read; empty for partners.</summary>
    Task<DrugRouteComparison> GetAsync(StatisticsScope scope, CancellationToken cancellationToken = default);
}
