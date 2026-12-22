using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <summary>Aggregated statistics report service.</summary>
public interface IStatisticsService
{
    /// <summary>Builds full statistics report for caller.</summary>
    Task<StatisticsReport> GetReportAsync(ViewerScope scope, int topN = 10, CancellationToken cancellationToken = default);
}
