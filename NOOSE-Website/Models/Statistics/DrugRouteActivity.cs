namespace NOOSE_Website.Models.Statistics;

/// <summary>One sighting reduced to what the figures need; the key keeps equal names apart.</summary>
public sealed record SightingPoint(DateTime SeenAt, int Count, string? Key, string Name);

/// <summary>Figures per sighting; a sum would count the same people twice.</summary>
public sealed record SightingFigures(int Sightings, double Average, int Peak, DateTime? LastAt)
{
    public static SightingFigures Empty { get; } = new(0, 0, 0, null);
}

/// <summary>Figures of one station.</summary>
public sealed record SightingGroup(string? Key, string Name, SightingFigures Figures);

/// <summary>Evaluation of one route within a window.</summary>
public sealed record DrugRouteActivity(SightingFigures Total, IReadOnlyList<DateTime> Dates,
    IReadOnlyList<ChartSeriesData> Trend, ChartMatrix Busy, IReadOnlyList<SightingGroup> Groups)
{
    public static DrugRouteActivity Empty { get; } = new(SightingFigures.Empty, [], [], ChartMatrix.Empty, []);
}

/// <summary>One route in the comparison.</summary>
public sealed record DrugRouteComparisonRow(string RouteId, string Designation, string? Substance, SightingFigures Figures);

/// <summary>Comparison of all routes the viewer may read.</summary>
public sealed record DrugRouteComparison(SightingFigures Total, ChartGrid Busiest, ChartMatrix Busy,
    IReadOnlyList<DrugRouteComparisonRow> Routes)
{
    public static DrugRouteComparison Empty { get; } = new(SightingFigures.Empty, ChartGrid.Empty, ChartMatrix.Empty, []);
}
