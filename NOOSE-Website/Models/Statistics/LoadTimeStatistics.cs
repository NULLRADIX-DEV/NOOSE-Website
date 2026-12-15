using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Models.Statistics;

/// <summary>One stored row as the statistics read it.</summary>
public sealed record LoadTimeCell(LoadTimeKind Kind, string Key, string Build, int Band, DateOnly Day,
    long Count, long ReadyMs, long FirstMs, long Queries, long DbMs);

/// <summary>Timings of one set of measurements; percentiles are estimated from the time bands.</summary>
public sealed record LoadTimeFigures(long Count, int? MedianMs, int? P90Ms, int AvgFirstMs, double AvgQueries, int AvgDbMs)
{
    public static readonly LoadTimeFigures None = new(0, null, null, 0, 0, 0);
}

/// <summary>One page or section: the chosen build and, when comparing, the other one.</summary>
public sealed record LoadTimeRow(LoadTimeKind Kind, string Key, LoadTimeFigures Figures, LoadTimeFigures? Compare);

/// <summary>A build seen in the range, with its number of measurements and the days it was measured.</summary>
public sealed record LoadTimeBuild(string Build, long Count, DateOnly FirstDay, DateOnly LastDay);

/// <summary>Load timings of a range, optionally for one build and compared with another.</summary>
public sealed record LoadTimeStatistics(
    DateOnly From,
    DateOnly To,
    DateOnly? FirstDay,
    IReadOnlyList<LoadTimeBuild> Builds,
    IReadOnlyDictionary<LoadTimeKind, (LoadTimeFigures Figures, LoadTimeFigures? Compare)> Totals,
    IReadOnlyList<LoadTimeRow> Rows)
{
    public static readonly LoadTimeStatistics Empty = new(default, default, null, [], new Dictionary<LoadTimeKind, (LoadTimeFigures, LoadTimeFigures?)>(), []);
}
