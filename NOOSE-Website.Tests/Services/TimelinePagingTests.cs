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
    public void Reset_shows_the_first_page_again()
    {
        var all = Entries(120);
        var grown = TimelinePaging.Grow(TimelinePaging.Grow(TimelinePaging.PageSize));
        Assert.Equal(all.Count, TimelinePaging.Take(all, grown).Count);

        var page = TimelinePaging.Take(all, TimelinePaging.Reset());

        Assert.Equal(TimelinePaging.PageSize, page.Count);
        Assert.Equal(70, TimelinePaging.Remaining(all.Count, TimelinePaging.Reset()));
    }

    [Fact]
    public void Nothing_new_drops_the_filter_and_resets_the_limit()
        => Assert.Equal((false, TimelinePaging.PageSize), TimelinePaging.AfterCount(0, true, 3 * TimelinePaging.PageSize));

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    [InlineData(2, false)]
    public void New_entries_or_no_filter_keep_the_limit(int newCount, bool onlyNew)
        => Assert.Equal((onlyNew, 150), TimelinePaging.AfterCount(newCount, onlyNew, 150));
}
