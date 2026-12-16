using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Services;

/// <summary>Display paging for the record timeline; the service still returns everything.</summary>
public static class TimelinePaging
{
    public const int PageSize = 50;

    public static IReadOnlyList<TimelineEntry> Take(IEnumerable<TimelineEntry> filtered, int limit)
        => filtered.Take(Math.Max(limit, 0)).ToList();

    public static int Remaining(int filteredCount, int limit)
        => Math.Max(filteredCount - Math.Max(limit, 0), 0);

    public static int Grow(int limit) => limit + PageSize;

    public static int Reset() => PageSize;

    /// <summary>Drops the new-only filter when nothing is new, back to the first page.</summary>
    public static (bool OnlyNew, int Limit) AfterCount(int newCount, bool onlyNew, int limit)
        => onlyNew && newCount == 0 ? (false, Reset()) : (onlyNew, limit);
}
