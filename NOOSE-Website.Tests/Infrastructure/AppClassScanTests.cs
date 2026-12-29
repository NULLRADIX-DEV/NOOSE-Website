using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>app.css keeps no noose- class that nothing names.</summary>
public sealed class AppClassScanTests
{
    // saved text only
    private static readonly string[] StoredOnly = ["noose-toc-3"];

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static List<string> Classes()
    {
        var css = File.ReadAllText(Path.Combine(Web(), "wwwroot", "app.css"));
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return Regex.Matches(css, @"\.(?<name>noose-[\w-]+)").Select(m => m.Groups["name"].Value).Distinct().ToList();
    }

    [Fact]
    public void Every_noose_class_is_named_somewhere()
    {
        var web = Web();
        var sources = new[] { "*.razor", "*.cs", "*.js" }
            .SelectMany(pattern => Directory.EnumerateFiles(web, pattern, SearchOption.AllDirectories))
            .Where(f => !Path.GetRelativePath(web, f).Replace('\\', '/').Split('/').Any(p => p is "bin" or "obj" or "lib"))
            .Select(File.ReadAllText)
            .ToList();

        var unnamed = Classes().Except(StoredOnly)
            .Where(name => !sources.Any(s => Regex.IsMatch(s, $@"(?<![\w-]){Regex.Escape(name)}(?![\w-])")))
            .ToList();

        Assert.Empty(unnamed);
    }

    [Fact]
    public void Stored_classes_keep_their_rules()
        => Assert.Empty(StoredOnly.Except(Classes()));
}
