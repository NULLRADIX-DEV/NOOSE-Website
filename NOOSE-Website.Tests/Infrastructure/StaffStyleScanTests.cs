using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Pins how the board and the chart of the house stay inside their window.</summary>
public sealed class StaffStyleScanTests
{
    private static string Sheet([CallerFilePath] string path = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", "nullradix.css"));

    private static string Rule(string selector)
    {
        var css = Sheet();
        var start = css.IndexOf(selector, StringComparison.Ordinal);
        Assert.True(start >= 0, $"No rule {selector}");
        return css[start..css.IndexOf('}', start)];
    }

    [Fact]
    public void Many_columns_scroll_inside_the_board()
    {
        var rule = Rule(":where(.nr) .brettseite .brett.breit {");

        Assert.Contains("grid-auto-flow: column;", rule);
        Assert.Contains("overflow-x: auto;", rule);
    }

    [Fact]
    public void A_phone_shows_the_chosen_column_only()
        => Assert.Contains("display: none;", Rule(":where(.nr) .brettseite .brett.breit section:not([data-auf]) {"));

    [Fact]
    public void The_names_of_the_house_scroll_beside_the_drawing()
        => Assert.Contains("overflow-y: auto;", Rule(":where(.nr) .hausplan .namen {"));
}
