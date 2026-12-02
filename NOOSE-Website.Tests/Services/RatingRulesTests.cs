using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Averages, total and validation of oral application rating sheets.</summary>
public class RatingRulesTests
{
    private static readonly RatingCategory A = new("a", "A", 0, false);
    private static readonly RatingCategory B = new("b", "B", 1, false);
    private static readonly RatingCategory C = new("c", "C", 2, true);

    private static IReadOnlyDictionary<string, int> Sheet(params (string Key, int Value)[] values)
        => values.ToDictionary(v => v.Key, v => v.Value);

    [Fact]
    public void Summarize_averages_per_category_and_total_over_active()
    {
        var summary = RatingRules.Summarize([Sheet(("a", 8), ("b", 6), ("c", 2)), Sheet(("a", 6), ("b", 9))], [A, B, C]);

        Assert.Equal(7.0, summary.Categories.Single(x => x.CategoryId == "a").Average);
        Assert.Equal(7.5, summary.Categories.Single(x => x.CategoryId == "b").Average);
        var archived = summary.Categories.Single(x => x.CategoryId == "c");
        Assert.True(archived.Archived);
        Assert.Equal(2.0, archived.Average);
        Assert.Equal(7.3, summary.Total);
        Assert.Equal(2, summary.RaterCount);
        Assert.Equal(["a", "b", "c"], summary.Categories.Select(x => x.CategoryId));
    }

    [Fact]
    public void Summarize_category_added_later_averages_only_sheets_that_have_it()
    {
        var d = new RatingCategory("d", "D", 3, false);

        var summary = RatingRules.Summarize([Sheet(("a", 4)), Sheet(("a", 6), ("d", 9))], [A, d]);

        var added = summary.Categories.Single(x => x.CategoryId == "d");
        Assert.Equal(1, added.Count);
        Assert.Equal(9.0, added.Average);
        Assert.Equal(7.0, summary.Total);
    }

    [Fact]
    public void Summarize_ignores_unknown_keys()
    {
        var summary = RatingRules.Summarize([Sheet(("a", 5), ("gone", 1))], [A]);

        Assert.Equal(["a"], summary.Categories.Select(x => x.CategoryId));
        Assert.Equal(5.0, summary.Total);
    }

    [Fact]
    public void Summarize_without_sheets_has_no_total()
    {
        var summary = RatingRules.Summarize([], [A, B]);

        Assert.Null(summary.Total);
        Assert.Equal(0, summary.RaterCount);
        Assert.Empty(summary.Categories);
    }

    [Fact]
    public void Summarize_with_only_archived_values_has_no_total()
    {
        var summary = RatingRules.Summarize([Sheet(("c", 3))], [A, C]);

        Assert.Null(summary.Total);
        Assert.Equal(1, summary.RaterCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void RequireValid_rejects_out_of_range(int value)
    {
        Assert.Throws<InvalidOperationException>(() => RatingRules.RequireValid(Sheet(("a", value), ("b", 5)), [A, B]));
    }

    [Fact]
    public void RequireValid_rejects_missing_active_category()
    {
        Assert.Throws<InvalidOperationException>(() => RatingRules.RequireValid(Sheet(("a", 5)), [A, B]));
    }

    [Fact]
    public void RequireValid_drops_archived_and_unknown_keys()
    {
        var valid = RatingRules.RequireValid(Sheet(("a", 1), ("b", 10), ("c", 4), ("x", 3)), [A, B, C]);

        Assert.Equal(["a", "b"], valid.Keys.OrderBy(k => k));
        Assert.Equal(10, valid["b"]);
    }

    [Fact]
    public void Defaults_are_the_five_seed_categories()
    {
        Assert.Equal(["auftreten", "kommunikation", "motivation", "fachwissen", "rollenspiel"],
            RatingRules.Defaults.OrderBy(c => c.Order).Select(c => c.Id));
        Assert.All(RatingRules.Defaults, c => Assert.False(c.Archived));
        Assert.Equal("Auftreten", RatingRules.Defaults[0].Name);
    }
}
