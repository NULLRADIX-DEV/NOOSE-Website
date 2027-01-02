using NOOSE_Website.Models.Changelog;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Changelog;

namespace NOOSE_Website.Tests.Services;

/// <summary>How the changelog page splits long releases into the updates that brought the lines.</summary>
public sealed class ChangelogUpdatesTests
{
    private static readonly DateTime Import = new(2026, 9, 12, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Earlier = new(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Latest = new(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);

    private static ChangelogEntryView Line(string id, DateTime arrived)
        => new(id, ChangelogKind.Neu, id, null, arrived);

    private static ChangelogReleaseView Release(string version, DateTime date, params ChangelogEntryView[] lines)
        => new(version, version, date, null, null, lines);

    private static readonly ChangelogReleaseView[] History =
    [
        Release("3.2.00", new DateTime(2026, 12, 15), Line("c", Latest), Line("b", Latest), Line("a", Earlier)),
        Release("1.1.00", new DateTime(2026, 8, 1), Line("z", Import)),
        Release("1.0.00", new DateTime(2026, 7, 1), Line("y", Import)),
    ];

    [Fact]
    public void One_release_splits_into_its_updates_newest_first()
    {
        var updates = ChangelogUpdates.From(History, null);

        Assert.Equal(["c", "b"], updates[0].Entries.Select(e => e.Id));
        Assert.Equal(new DateTime(2026, 12, 22), updates[0].Date);
        Assert.Equal(["a"], updates[1].Entries.Select(e => e.Id));
    }

    [Fact]
    public void The_first_import_keeps_its_releases_and_their_dates()
    {
        var updates = ChangelogUpdates.From(History, null);

        Assert.Equal(["1.1.00", "1.0.00"], updates.Skip(2).Select(u => u.Version));
        Assert.Equal(new DateTime(2026, 8, 1), updates[2].Date);
    }

    [Fact]
    public void An_update_across_two_releases_is_one_group()
    {
        var updates = ChangelogUpdates.From(
            [Release("3.3.00", Latest, Line("n", Latest)), .. History], null);

        Assert.Equal("3.3.00", updates[0].Version);
        Assert.Equal(["n", "c", "b"], updates[0].Entries.Select(e => e.Id));
    }

    [Fact]
    public void An_update_names_the_number_of_its_newest_line()
    {
        var updates = ChangelogUpdates.From(
        [
            Release("4.0.00", new DateTime(2026, 12, 31),
                Line("late", Latest.AddDays(2)) with { Number = "4.0.07" }, Line("ten", Latest) with { Number = "4.0.10" },
                Line("nine", Latest) with { Number = "4.0.09" }, Line("one", Earlier) with { Number = "4.0.01" }),
            Release("1.0.00", new DateTime(2026, 7, 1), Line("y", Import)),
        ], null);

        // the site stays at 4.0.10
        Assert.Equal(["4.0.10", "4.0.10", "4.0.01", "1.0.00"], updates.Select(u => u.Version));
    }

    [Theory]
    [InlineData("4.0.12-antwortfeld", "4.0.12")]
    [InlineData("4.0.08-pin-pad", "4.0.08")]
    [InlineData("1.1-alt", null)]
    [InlineData("frei", null)]
    [InlineData(null, null)]
    public void A_line_carries_the_number_of_its_key(string? key, string? number) => Assert.Equal(number, ChangelogNumbers.Of(key));

    [Fact]
    public void Every_shipped_line_has_a_number()
        => Assert.All(NOOSE_Website.Infrastructure.Changelog.ChangelogContent.Releases.SelectMany(r => r.Entries), e => Assert.NotNull(ChangelogNumbers.Of(e.Key)));

    [Fact]
    public void Only_lines_after_the_last_visit_are_unread()
    {
        var updates = ChangelogUpdates.From(History, Earlier.AddHours(1));

        Assert.Equal([2, 0, 0, 0], updates.Select(u => u.Unread));
    }

    [Fact]
    public void A_first_visit_has_nothing_unread()
        => Assert.All(ChangelogUpdates.From(History, null), u => Assert.Equal(0, u.Unread));

    [Fact]
    public void No_lines_give_no_updates() => Assert.Empty(ChangelogUpdates.From([], null));
}
