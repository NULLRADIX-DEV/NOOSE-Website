using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The gliding marker leaves the resting active styles alone and only takes over while it glides.</summary>
public sealed class MotionRestStyleTests
{
    private const string MotionMarker = "/* === Bewegung === */";
    private const string MobileMarker = "/* === Handy-Ansicht === */";

    private static readonly string[] ActiveSelectors =
        [".record-rail-aktiv", ".mud-nav-link.active", ".noose-nav-rail-active"];

    private static string AppCss([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "app.css"));

    private static string Css() => Regex.Replace(File.ReadAllText(AppCss()), @"/\*.*?\*/", "", RegexOptions.Singleline);

    private static string MotionSection()
    {
        var raw = File.ReadAllText(AppCss());
        var start = raw.IndexOf(MotionMarker, StringComparison.Ordinal);
        var end = raw.IndexOf(MobileMarker, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "Bewegung-Abschnitt fehlt");
        return Regex.Replace(raw[start..end], @"/\*.*?\*/", "", RegexOptions.Singleline);
    }

    [Fact]
    public void Rest_style_is_untouched()
    {
        var css = Css();

        Assert.Contains(".record-rail .record-rail-aktiv,\n.record-rail .record-rail-aktiv:hover {\n    background-color: color-mix(in srgb, var(--mud-palette-primary) 26%, transparent);", css.Replace("\r\n", "\n"));
        Assert.Contains("box-shadow: inset 3px 0 0 var(--mud-palette-primary-lighten);", css);
        Assert.Contains(".noose-nav-rail-active {\n    background-color: var(--mud-palette-primary-hover);\n    box-shadow: inset 3px 0 0 0 var(--mud-palette-primary);", css.Replace("\r\n", "\n"));
        Assert.Contains(".mud-navmenu .mud-nav-link.active:not(.mud-nav-link-disabled),", css);

        var motion = MotionSection();
        foreach (Match rule in Regex.Matches(motion, @"([^{}]+)\{([^{}]*)\}"))
        {
            var selector = rule.Groups[1].Value;
            if (ActiveSelectors.Any(selector.Contains))
            {
                Assert.Matches(@"\.(gleitet|gleiter-ende)\b", selector);
            }
        }
    }

    [Fact]
    public void Gliding_classes_sit_below_their_hosts_in_every_selector()
    {
        var motion = MotionSection();
        foreach (Match rule in Regex.Matches(motion, @"([^{}]+)\{[^{}]*\}"))
        {
            foreach (var selector in rule.Groups[1].Value.Split(','))
            {
                var text = selector.Trim();
                if (!Regex.IsMatch(text, @"\.(gleitet|gleiter-ende)\b"))
                {
                    continue;
                }

                Assert.DoesNotMatch(@"\.(gleitet|gleiter-ende)\b.*\.(record-rail|noose-nav-rail)(?![\w-])", text);
                if (text.Contains(".noose-nav-rail"))
                {
                    Assert.Matches(@"\.noose-nav-rail\.(gleitet|gleiter-ende)\b", text);
                }
            }
        }
    }

    [Fact]
    public void Pill_never_catches_the_pointer()
    {
        var motion = MotionSection();
        var rule = Regex.Match(motion, @"\.noose-gleiter\s*\{([^{}]*)\}");

        Assert.True(rule.Success, ".noose-gleiter fehlt im Bewegung-Abschnitt");
        Assert.Contains("pointer-events: none", rule.Groups[1].Value);
        Assert.Contains("will-change: transform", rule.Groups[1].Value);
    }

    [Fact]
    public void Pill_animates_transform_only_with_the_tokens()
    {
        var motion = MotionSection();

        Assert.Matches(@"transition:\s*transform var\(--noose-dauer\) var\(--noose-kurve\)", motion);
    }
}
