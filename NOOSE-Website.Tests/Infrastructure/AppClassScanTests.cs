using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The style sheets keep no class that no code names.</summary>
public sealed class AppClassScanTests
{
    private static readonly (string Sheet, string Name, string Why)[] Exceptions =
    [
        ("app.css", "blazor-error-boundary", "set by Blazor"),
        ("app.css", "picker-dialog", "set by Google"),
        ("app.css", "picker-dialog-bg", "set by Google"),
        ("app.css", "noose-toc-2", "built from the level, stored text"),
        ("app.css", "noose-toc-3", "built from the level, stored text"),
        ("nr/nullradix.css", "reiter", "pinned by the mockup"),
        ("nr/nullradix.css", "seite-rueck", "built in buch.js"),
        ("nr/nullradix.css", "seite-vorder", "built in buch.js"),
        ("nr/weitere.css", "frage-titel", "pinned by the mockup"),
        ("nr/weitere.css", "schreibfeld", "pinned by the mockup"),
        ("nr/weitere.css", "werkleiste", "pinned by the mockup"),
    ];

    private static readonly Lazy<HashSet<string>> Words = new(ReadWords);

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    /// <summary>Every word of the code, comments removed.</summary>
    private static HashSet<string> ReadWords()
    {
        var web = Web();
        return new[] { "*.razor", "*.cs", "*.js" }
            .SelectMany(pattern => Directory.EnumerateFiles(web, pattern, SearchOption.AllDirectories))
            .Where(f => !Path.GetRelativePath(web, f).Replace('\\', '/').Split('/').Any(p => p is "bin" or "obj" or "lib" or "Migrations"))
            .Select(f => Regex.Replace(File.ReadAllText(f), @"@\*.*?\*@|(?<!\w)/\*.*?\*/|(?<!:)//[^\n]*", " ", RegexOptions.Singleline))
            .SelectMany(text => Regex.Matches(text, @"[\w-]+").Select(m => m.Value))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Classes in the selectors of a sheet, without those of the libraries.</summary>
    private static List<string> Classes(string sheet)
    {
        var css = Regex.Replace(File.ReadAllText(Path.Combine(Web(), "wwwroot", sheet)), @"/\*.*?\*/", "", RegexOptions.Singleline);
        return Regex.Matches(css, @"(?<selector>[^{};]+)\{")
            .SelectMany(m => Regex.Matches(Regex.Replace(m.Groups["selector"].Value, @"""[^""]*""", ""), @"\.(?<name>[a-zA-Z_][\w-]*)"))
            .Select(m => m.Groups["name"].Value)
            .Where(name => !name.StartsWith("mud-", StringComparison.Ordinal) && !name.StartsWith("ql-", StringComparison.Ordinal))
            .Distinct()
            .ToList();
    }

    [Theory]
    [InlineData("app.css")]
    [InlineData("nr/nullradix.css")]
    [InlineData("nr/weitere.css")]
    [InlineData("nr/amt.css")]
    public void Every_class_is_named_in_the_code(string sheet)
    {
        var classes = Classes(sheet);
        // guards the pattern
        Assert.True(classes.Count > 30, $"only {classes.Count} classes found");

        Assert.Equal(Exceptions.Where(e => e.Sheet == sheet).Select(e => e.Name).Order(StringComparer.Ordinal),
            classes.Where(name => !Words.Value.Contains(name)).Order(StringComparer.Ordinal));
    }
}
