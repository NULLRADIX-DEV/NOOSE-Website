using System.Globalization;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <summary>Turns sightings into figures and chart data; no database.</summary>
public static class DrugRouteActivityCalculator
{
    private static readonly string[] Weekdays = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];

    /// <summary>Everything the record section shows for the scope's window.</summary>
    public static DrugRouteActivity Build(IEnumerable<SightingPoint> points, StatisticsScope scope, DateTime nowUtc)
    {
        var start = scope.StartUtc(nowUtc);
        var window = points.Where(p => p.SeenAt >= start).ToList();
        if (window.Count == 0)
        {
            return DrugRouteActivity.Empty;
        }

        var buckets = StatisticsBuckets.Starts(scope, nowUtc);
        // gaps stay gaps
        var seen = window.GroupBy(p => StatisticsBuckets.IndexOf(buckets, p.SeenAt))
            .Where(g => g.Key >= 0)
            .OrderBy(g => g.Key)
            .Select(g => (Start: buckets[g.Key], Figures: Figures(g)))
            .ToList();

        return new DrugRouteActivity(Figures(window), seen.Select(s => s.Start).ToList(),
            [
                new ChartSeriesData("Durchschnitt", seen.Select(s => Math.Round(s.Figures.Average, 1)).ToList()),
                new ChartSeriesData("Höchstwert", seen.Select(s => (double)s.Figures.Peak).ToList()),
            ],
            BusyHours(window), Groups(window));
    }

    /// <summary>Count, average, peak and latest time of the sightings.</summary>
    public static SightingFigures Figures(IEnumerable<SightingPoint> points)
    {
        var list = points.ToList();
        return list.Count == 0
            ? SightingFigures.Empty
            : new SightingFigures(list.Count, list.Average(p => p.Count), list.Max(p => p.Count), list.Max(p => p.SeenAt));
    }

    /// <summary>Average head count per local weekday and hour.</summary>
    public static ChartMatrix BusyHours(IEnumerable<SightingPoint> points)
    {
        var cells = Enumerable.Range(0, 7).Select(_ => new int[24]).ToList();
        foreach (var slot in points.GroupBy(p =>
        {
            var local = Local(p.SeenAt);
            return (Day: ((int)local.DayOfWeek + 6) % 7, local.Hour);
        }))
        {
            cells[slot.Key.Day][slot.Key.Hour] = (int)Math.Round(slot.Average(p => p.Count), MidpointRounding.AwayFromZero);
        }
        var max = cells.SelectMany(c => c).Max();
        return max == 0
            ? ChartMatrix.Empty
            : new ChartMatrix(Weekdays,
                Enumerable.Range(0, 24).Select(h => h.ToString("00", CultureInfo.InvariantCulture)).ToList(),
                cells.Select(c => (IReadOnlyList<int>)c).ToList(), max);
    }

    /// <summary>Figures per key, busiest first.</summary>
    public static IReadOnlyList<SightingGroup> Groups(IEnumerable<SightingPoint> points)
        => points.GroupBy(p => p.Key)
            .Select(g => new SightingGroup(g.Key, g.First().Name, Figures(g)))
            .OrderByDescending(g => g.Figures.Average)
            .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>Stored UTC time as local time.</summary>
    public static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    /// <summary>Average as the page prints it.</summary>
    public static string Average(SightingFigures figures)
        => figures.Sightings == 0 ? "—" : figures.Average.ToString("0.0", CultureInfo.GetCultureInfo("de-DE"));

    /// <summary>Peak as the page prints it.</summary>
    public static string Peak(SightingFigures figures) => figures.Sightings == 0 ? "—" : figures.Peak.ToString();

    /// <summary>Latest sighting as the page prints it.</summary>
    public static string Last(SightingFigures figures)
        => figures.LastAt is { } at ? Local(at).ToString("dd.MM.yyyy HH:mm") : "—";
}
