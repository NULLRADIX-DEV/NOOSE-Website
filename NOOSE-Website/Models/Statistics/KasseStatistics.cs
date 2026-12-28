using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Kasse;

namespace NOOSE_Website.Models.Statistics;

/// <summary>Aggregated treasury statistics for the statistics page.</summary>
public record KasseStatistics(
    decimal SchwarzgeldBalance,
    decimal GruengeldBalance,
    decimal TotalDeposits,
    decimal TotalWithdrawals,
    ChartGrid MovementsOverTime,
    ChartGrid Balances,
    IReadOnlyList<DistributionSegment> TopReasons)
{
    /// <summary>How long both accounts together last.</summary>
    public CashOutlook? Outlook { get; init; }

    public static KasseStatistics Empty { get; } =
        new(0m, 0m, 0m, 0m, ChartGrid.Empty, ChartGrid.Empty, []);
}
