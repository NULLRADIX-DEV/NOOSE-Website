using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class TimelinePagingTests
{
    private static List<TimelineEntry> Entries(int count)
        => Enumerable.Range(0, count)
            .Select(i => new TimelineEntry(
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(-i),
                TimelineCategory.Change, $"E{i}", null, null, null))
            .ToList();

    [Fact]
    public void First_page_has_page_size_entries_in_order()
    {
        var all = Entries(120);

        var page = TimelinePaging.Take(all, TimelinePaging.PageSize);

        Assert.Equal(TimelinePaging.PageSize, page.Count);
        Assert.Equal(all.Take(TimelinePaging.PageSize), page);
    }

    [Fact]
    public void Remaining_counts_the_rest()
        => Assert.Equal(70, TimelinePaging.Remaining(120, TimelinePaging.PageSize));

    [Fact]
    public void Limit_beyond_count_returns_all()
    {
        var all = Entries(10);

        Assert.Equal(all, TimelinePaging.Take(all, 500));
        Assert.Equal(0, TimelinePaging.Remaining(10, 500));
    }

    [Fact]
    public void Empty_list_has_no_remaining()
    {
        Assert.Empty(TimelinePaging.Take([], TimelinePaging.PageSize));
        Assert.Equal(0, TimelinePaging.Remaining(0, TimelinePaging.PageSize));
    }

    [Fact]
    public void Filter_change_resets_the_limit()
    {
        var grown = TimelinePaging.Grow(TimelinePaging.Grow(TimelinePaging.PageSize));

        Assert.Equal(3 * TimelinePaging.PageSize, grown);
        Assert.Equal(TimelinePaging.PageSize, TimelinePaging.Reset());
    }
}
