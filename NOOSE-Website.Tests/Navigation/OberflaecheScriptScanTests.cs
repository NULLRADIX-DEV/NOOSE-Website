using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The button script reads every button first and writes second, and never asks the computed style.</summary>
public sealed class OberflaecheScriptScanTests
{
    private const string CssMarker = "/* icon-only buttons, label as tooltip; filled, counts, save, lone keep text */";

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
        => Regex.Replace(Regex.Replace(Regex.Replace(selector, @"\s+", " "), @"\s*([,>(])\s*", "$1"), @"\s+\)", ")").Trim();

    private static string CssRuleBefore(string css, string declaration)
    {
        var at = css.IndexOf(CssMarker, StringComparison.Ordinal);
        Assert.True(at >= 0, "CSS-Regel icon-only buttons fehlt");
        var body = css.IndexOf(declaration, at, StringComparison.Ordinal);
        Assert.True(body > at, $"{declaration} fehlt hinter dem Marker");
        var open = css.LastIndexOf('{', body);
        var close = css.LastIndexOf('}', open);
        return css[(close + 1)..open];
    }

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
    public void Has_selector_is_guarded_by_a_support_check()
    {
        var script = Script();
        Assert.Matches(@"HAS_SUPPORT\s*=[^;]*CSS\.supports\(\s*'selector\(:has\(", script);
        Assert.Matches(@"HAS_SUPPORT\s*&&\s*button\.matches\(ICON_BASE\)", script);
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
        var label = CssRuleBefore(css, "font-size: 0;");
        var jsSelector = Normalise(js.Groups["s"].Value);

        Assert.Contains(":not([data-noose-text])", jsSelector);
        Assert.Equal(Normalise(selector), jsSelector);
        Assert.Equal(Normalise(label), jsSelector + ">.mud-button-label");
        Assert.Matches(@"\.matches\(\s*ICON_", Script());
    }

    [Fact]
    public void Text_node_records_are_filtered_early()
    {
        var script = Script();
        var observer = Between(script, "new MutationObserver(", ".observe(");
        Assert.Matches(@"characterData:\s*true", script);
        Assert.Matches(@"record\.type\s*===\s*'characterData'[^\n]*closest\('\.mud-button-label'\)", observer);
        var filter = observer.IndexOf("closest('.mud-button-label')", StringComparison.Ordinal);
        var collect = observer.IndexOf("collect(record.target", StringComparison.Ordinal);
        Assert.True(filter >= 0, "closest('.mud-button-label') fehlt im Observer");
        Assert.True(collect > filter, "gefiltert wird vor dem Sammeln");
    }

    [Fact]
    public void Fluid_clones_and_the_tip_never_trigger_a_rescan()
    {
        var script = Script();
        var only = Between(script, "function overlayOnly(", "new MutationObserver(");
        Assert.Contains("node.nodeType === 1", only);
        Assert.Contains("classList.contains('noose-nachbild')", only);
        Assert.Contains("classList.contains('noose-tip')", only);

        var observer = Between(script, "new MutationObserver(", ".observe(");
        var skip = observer.IndexOf("if (record.type === 'childList' && [].every.call(record.addedNodes, overlayOnly) && [].every.call(record.removedNodes, overlayOnly)) { return; }", StringComparison.Ordinal);
        var collect = observer.IndexOf("collect(record.target", StringComparison.Ordinal);
        Assert.True(skip >= 0, "Klone und Tooltip werden nicht übersprungen");
        Assert.True(collect > skip, "übersprungen wird vor dem Sammeln");
        Assert.Contains("record.addedNodes.forEach(function (node) { if (!overlayOnly(node)) { collect(node, true); } });", observer);
    }
}
