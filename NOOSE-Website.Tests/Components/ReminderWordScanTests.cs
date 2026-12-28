using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>What was a "Wiedervorlage" reads "Reminder" wherever a person sees it.</summary>
public sealed class ReminderWordScanTests
{
    // names, not texts
    private static readonly (string Pattern, string Why)[] Names =
    [
        (@"/wiedervorlagen\b", "address, old links keep working"),
        (@"""wiedervorlagen(?:\.rueckstand|-rueckstand)?""", "slug or key of a section, favourite or handbook page"),
        (@"""(?:art|beg)-wiedervorlagen?(?:-rueckstand)?""", "key of a handbook article"),
        (@"""vorschlag_wiedervorlage""", "stored name of a tool of the assistant"),
        (@"""wiedervorlagen \(lies_akteninhalt\)""", "section name of a tool of the assistant"),
        (@"""wiedervorlagen?"" (?==>|=> |or|,)|or ""wiedervorlagen?""", "slash command Discord may still hold"),
        (@"\bMeetingMeasureKind\.Wiedervorlage\b|^\s*Wiedervorlage = 1,", "stored value"),
        (@"\bWiedervorlagen?Async\b", "method"),
        (@"\[Table\(""Wiedervorlagen""\)\]", "table"),
    ];

    // history stays
    private static readonly string[] Past = ["Data/Migrations/", "Infrastructure/Changelog/ChangelogContent.cs"];

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IEnumerable<(string Name, string Path)> Files()
        => Directory.EnumerateFiles(Project(), "*.*", SearchOption.AllDirectories)
            .Select(path => (Name: Path.GetRelativePath(Project(), path).Replace('\\', '/'), path))
            .Where(f => Path.GetExtension(f.Name) is ".cs" or ".razor" or ".js" or ".css" or ".html" or ".json" or ".webmanifest")
            .Where(f => !Regex.IsMatch(f.Name, "^(bin|obj|App_Data|wwwroot/lib)/") && !Past.Any(p => f.Name.StartsWith(p, StringComparison.Ordinal)));

    [Fact]
    public void No_text_says_the_old_word()
    {
        var files = Files().ToList();
        Assert.True(files.Count > 1500, $"nur {files.Count} Dateien gelesen");

        var hits = new List<string>();
        foreach (var (name, path) in files)
        {
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                var rest = Names.Aggregate(lines[i], (text, known) => Regex.Replace(text, known.Pattern, string.Empty));
                if (rest.Contains("wiedervorlage", StringComparison.OrdinalIgnoreCase))
                {
                    hits.Add($"{name}:{i + 1} {lines[i].Trim()}");
                }
            }
        }
        Assert.Empty(hits);
    }

    [Fact]
    public void Every_exception_is_still_needed()
    {
        var all = string.Join('\n', Files().Select(f => File.ReadAllText(f.Path).ReplaceLineEndings("\n")));

        Assert.All(Names, n => Assert.True(Regex.IsMatch(all, n.Pattern, RegexOptions.Multiline), $"nicht mehr nötig: {n.Pattern} ({n.Why})"));
    }
}
