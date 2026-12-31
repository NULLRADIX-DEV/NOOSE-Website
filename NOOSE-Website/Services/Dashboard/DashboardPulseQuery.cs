using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Dashboard;

/// <summary>Folds change-log rows onto the last thirty local days.</summary>
internal static class DashboardPulseQuery
{
    private const int DayCount = 30;

    /// <summary>Thirty days ending today, oldest first.</summary>
    /// <param name="rows">Already filtered to what the viewer may count.</param>
    public static async Task<IReadOnlyList<ChartDay>> DaysAsync(IQueryable<AuditLog> rows, DateOnly today,
        CancellationToken cancellationToken)
    {
        var start = MeetingTime.ToUtc(today.AddDays(1 - DayCount).ToDateTime(TimeOnly.MinValue));

        // whole-hour offsets
        var hours = await rows
            .Where(a => a.Timestamp >= start)
            .GroupBy(a => new { a.Timestamp.Year, a.Timestamp.Month, a.Timestamp.Day, a.Timestamp.Hour })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, g.Key.Hour, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var perDay = new Dictionary<DateOnly, int>();
        foreach (var hour in hours)
        {
            var day = MeetingTime.Day(new DateTime(hour.Year, hour.Month, hour.Day, hour.Hour, 0, 0, DateTimeKind.Utc));
            perDay[day] = perDay.GetValueOrDefault(day) + hour.Count;
        }
        return Fill(today, perDay);
    }

    /// <summary>The thirty days, zero where nothing happened.</summary>
    public static IReadOnlyList<ChartDay> Fill(DateOnly today, IReadOnlyDictionary<DateOnly, int> perDay)
        => Enumerable.Range(0, DayCount)
            .Select(i => today.AddDays(i + 1 - DayCount))
            .Select(day => new ChartDay(day, perDay.GetValueOrDefault(day)))
            .ToList();
}
