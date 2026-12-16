using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The button script reads every button first and writes second, and never asks the computed style.</summary>
public sealed class OberflaecheScriptScanTests
{
    private const string CssMarker = "/* icon-only buttons, label as tooltip; filled, counts, save keep text */";

    private static string RepoFile(string callerFile, params string[] parts)
        => Path.GetFullPath(Path.Combine([Path.GetDirectoryName(callerFile)!, "..", "..", "NOOSE-Website", "wwwroot", .. parts]));

    private static string Script([CallerFilePath] string here = "")
        => File.ReadAllText(RepoFile(here, "js", "oberflaeche.js"));

    private static string AppCss([CallerFilePath] string here = "")
        => File.ReadAllText(RepoFile(here, "app.css"));

    private static string Between(string source, string start, string end)
    {
        var from = source.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"{start} fehlt");
        var to = source.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to > from, $"{end} fehlt hinter {start}");
        return source[from..to];
    }

    private static string Normalise(string selector)
        => Regex.Replace(selector.Replace(":not([data-noose-text])", ""), @"\s+", "");

    [Fact]
    public void Icon_base_replacement_changes_the_selector()
    {
        var script = Script();
        var only = Regex.Match(script, @"var ICON_ONLY = '([^']*)';").Groups[1].Value;
        var replace = Regex.Match(script, @"ICON_BASE = ICON_ONLY\.replace\('([^']*)'").Groups[1].Value;

        Assert.NotEmpty(only);
        Assert.NotEmpty(replace);
        Assert.Contains(replace, only);
    }

    [Fact]
    public void No_computed_style_in_the_flush_path()
    {
        var script = Script();
        var rail = script.IndexOf("window.nooseRailFit", StringComparison.Ordinal);
        Assert.True(rail > 0);
        Assert.DoesNotContain("getComputedStyle", script[..rail]);
        Assert.Contains("getComputedStyle", script[rail..]);
    }

    [Fact]
    public void Flush_reads_before_it_writes()
    {
        var flush = Between(Script(), "function flush()", "function collect(");
        var read = Regex.Match(flush, @"\.map\(\s*read\s*\)");
        var write = Regex.Match(flush, @"\.forEach\(\s*write\s*\)");
        Assert.True(read.Success, "Lesedurchgang .map(read) fehlt in flush");
        Assert.True(write.Success, "Schreibdurchgang .forEach(write) fehlt in flush");
        Assert.True(read.Index < write.Index, "gelesen wird vor dem Schreiben");
    }

    [Fact]
    public void Icon_only_selector_matches_the_css()
    {
        var js = Regex.Match(Script(), @"var\s+ICON_ONLY\s*=\s*'(?<s>[^']+)'");
        Assert.True(js.Success, "ICON_ONLY fehlt im Skript");

        var css = AppCss();
        var at = css.IndexOf(CssMarker, StringComparison.Ordinal);
        Assert.True(at >= 0, "CSS-Regel icon-only buttons fehlt");
        var rest = css[(at + CssMarker.Length)..];
        var selector = rest[..rest.IndexOf('{')];

        Assert.Equal(Normalise(selector), Normalise(js.Groups["s"].Value));
        Assert.Matches(@"\.matches\(\s*ICON_", Script());
    }

    [Fact]
    public void Text_node_records_are_filtered_early()
    {
        var script = Script();
        var observer = Between(script, "new MutationObserver(", ".observe(");
        Assert.Matches(@"characterData:\s*true", script);
        var filter = observer.IndexOf("closest('.mud-button-label')", StringComparison.Ordinal);
        var collect = observer.IndexOf("collect(record.target", StringComparison.Ordinal);
        Assert.True(filter >= 0, "closest('.mud-button-label') fehlt im Observer");
        Assert.True(collect > filter, "gefiltert wird vor dem Sammeln");
    }
}
