using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Services;

/// <summary>Structural guard that the way of a score is actually shown somewhere.</summary>
/// <remarks>The curve was once built, tested and shown nowhere for months, with nothing red.</remarks>
public class ScoreTrendWiringTests
{
    /// <summary>The views that carry a score and therefore owe the reader its direction.</summary>
    private static readonly string[][] Wired =
    [
        ["Pages", "Watchlist", "MyBeobachteten.razor"],
    ];

    [Fact]
    public void EveryScoredListDrawsTheTrend()
    {
        var missing = Wired
            .Select(parts => Path.Combine([Root(), .. parts]))
            .Where(path => !File.ReadAllText(path).Contains("GetSparklinesAsync(", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(missing.Count == 0,
            "Diese Ansichten zeigen einen Bedrohungs-Score, aber keinen Verlauf: "
            + string.Join(", ", missing.Order(StringComparer.Ordinal)));
    }

    [Fact]
    public void Every_drawn_curve_is_also_told_in_words()
    {
        var rows = File.ReadAllText(Path.Combine(Root(), "..", "Models", "Shift", "WatchRows.cs"));

        Assert.Contains("Scenes.Scenes.Curve(line.Trend)", rows, StringComparison.Ordinal);
        Assert.Contains("Trend(line.Trend)", rows, StringComparison.Ordinal);
    }

    [Fact]
    public void The_faction_list_says_the_direction_in_words()
        => Assert.Contains("vorher {before}", File.ReadAllText(Path.Combine(Root(), "Pages", "Factions", "FactionsList.razor")),
            StringComparison.Ordinal);

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));
}
