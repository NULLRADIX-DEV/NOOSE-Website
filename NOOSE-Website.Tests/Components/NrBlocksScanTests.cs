using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>The shared blocks look like the template, and rebuilt pages are made of them.</summary>
public sealed class NrBlocksScanTests
{
    // in the template without a rule of their own
    private static readonly string[] Unstyled = ["liste-kopf", "zeilen", "eintraege",
        // on paper only, styled in app.css
        "druck-foto", "druck-foto-bild", "druck-foto-text"];

    private static readonly Regex ClassAttribute = new(@"\bclass=""(?<value>(?:@\((?:[^()]|\([^()]*\))*\)|[^""])*)""",
        RegexOptions.Compiled);

    private static readonly Regex Expression = new(@"@\((?:[^()]|\([^()]*\))*\)", RegexOptions.Compiled);

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IReadOnlyList<(string Name, string Text)> Blocks()
    {
        var files = Directory.GetFiles(Path.Combine(Project(), "Components", "Common", "Nr"), "*.razor")
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
        // guards the path
        Assert.True(files.Count >= 13, $"only {files.Count} blocks found");
        return files;
    }

    // literal names plus those chosen inside an expression
    private static IEnumerable<string> ClassNames(string razor)
    {
        foreach (Match attribute in ClassAttribute.Matches(razor))
        {
            var value = attribute.Groups["value"].Value;
            var chosen = Expression.Matches(value)
                .SelectMany(e => Regex.Matches(e.Value, "\"(?<name>[a-z-]+)\"").Select(m => m.Groups["name"].Value));
            foreach (var name in Expression.Replace(value, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).Concat(chosen))
            {
                yield return name;
            }
        }
    }

    [Fact]
    public void Blocks_emit_the_mockup_classes()
    {
        var sheet = string.Concat(new[] { "nullradix.css", "weitere.css" }
            .Select(name => File.ReadAllText(Path.Combine(Project(), "wwwroot", "nr", name))));

        var strangers = Blocks()
            .SelectMany(b => ClassNames(b.Text).Select(name => (b.Name, Class: name)))
            .Where(c => !Unstyled.Contains(c.Class) && !Regex.IsMatch(sheet, $@"\.{Regex.Escape(c.Class)}(?![\w-])"))
            .Select(c => $"{c.Name}: {c.Class}")
            .ToList();

        Assert.Empty(strangers);
    }

    [Fact]
    public void No_block_uses_MudTable_MudPaper_MudChip_or_MudIcon()
        => Assert.Empty(Blocks()
            .Where(b => Regex.IsMatch(b.Text, @"<Mud(Table|DataGrid|Paper|Chip|Icon)"))
            .Select(b => b.Name));

    [Fact]
    public void Built_pages_use_the_blocks()
    {
        string[] banned = ["<MudTable", "<MudDataGrid", "<MudPaper", "<MudChip", "<MudAlert", "Color=\"Color.", "Typo.h4"];

        var offenders = NrPages.Built
            .SelectMany(page =>
            {
                var text = File.ReadAllText(Path.Combine(Project(), page));
                return banned.Where(b => text.Contains(b, StringComparison.Ordinal)).Select(b => $"{page}: {b}");
            })
            .ToList();

        Assert.Empty(offenders);
    }
}
