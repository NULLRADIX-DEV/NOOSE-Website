using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Every script and style is served under a fingerprinted name; no hand-kept version query is left.</summary>
/// <remarks>
/// The import map only rewrites addresses without a query, so a <c>?v=</c> on a module import bypasses the hash and
/// loads the unfingerprinted file without a long cache lifetime.
/// </remarks>
public sealed class AssetFingerprintScanTests
{
    private static readonly Regex VersionQuery = new(@"\.js\?v=", RegexOptions.Compiled);

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IEnumerable<string> SourceFiles(params string[] patterns)
    {
        var root = SourceRoot();
        Assert.True(Directory.Exists(root), $"Quellordner nicht gefunden: {root}");
        var skip = new[] { $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}" };
        return patterns
            .SelectMany(p => Directory.EnumerateFiles(root, p, SearchOption.AllDirectories))
            .Where(f => !skip.Any(s => f.Contains(s, StringComparison.Ordinal)));
    }

    [Fact]
    public void No_module_import_carries_a_version_query()
    {
        var root = SourceRoot();
        var jsRoot = Path.Combine(root, "wwwroot", "js") + Path.DirectorySeparatorChar;
        var files = SourceFiles("*.razor", "*.cs")
            .Concat(SourceFiles("*.js").Where(f => f.StartsWith(jsRoot, StringComparison.OrdinalIgnoreCase)));

        var hits = files
            .Where(f => !f.EndsWith("praesentation.js", StringComparison.OrdinalIgnoreCase))
            .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, line, n: i + 1)))
            .Where(x => VersionQuery.IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(root, x.f)}:{x.n}")
            .ToList();

        Assert.True(hits.Count == 0, "Modulimporte mit ?v=: " + string.Join(", ", hits));
    }

    [Fact]
    public void Every_imported_module_exists_in_wwwroot()
    {
        var root = SourceRoot();
        var constants = typeof(ModuleImports)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .ToList();
        Assert.NotEmpty(constants);

        foreach (var field in constants)
        {
            var value = (string)field.GetRawConstantValue()!;
            Assert.StartsWith("./", value);
            Assert.DoesNotContain('?', value);
            var path = Path.Combine(root, "wwwroot", value[2..].Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"{field.Name}: {value} fehlt in wwwroot");
        }
    }

    [Fact]
    public void App_html_loads_mudblazor_through_assets()
    {
        var app = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "App.razor"));

        Assert.Contains("@Assets[\"_content/MudBlazor/MudBlazor.min.css\"]", app);
        Assert.Contains("@Assets[\"_content/MudBlazor/MudBlazor.min.js\"]", app);
        Assert.DoesNotMatch(@"(href|src)=""_content/MudBlazor/", app);
    }

    [Theory]
    [InlineData("graph.js")]
    [InlineData("kalender.js")]
    [InlineData("richtext.js")]
    [InlineData("statistik-charts.js")]
    public void Script_loaders_resolve_libraries_through_the_asset_map(string file)
    {
        var text = File.ReadAllText(Path.Combine(SourceRoot(), "wwwroot", "js", file));

        Assert.Contains("src = window.nooseAsset(", text);
        Assert.DoesNotMatch(@"\.src = '", text);
    }
}
