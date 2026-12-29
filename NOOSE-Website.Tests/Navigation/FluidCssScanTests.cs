using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace NOOSE_Website.Tests.Navigation;

public class FluidCssScanTests
{
    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Section()
    {
        var css = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));
        var start = css.IndexOf("/* === Fluidity === */", StringComparison.Ordinal);
        var end = css.IndexOf("/* === Handy-Ansicht === */", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        return Regex.Replace(css[start..end], @"/\*.*?\*/", "", RegexOptions.Singleline);
    }

    private static List<(string Selector, string Body)> Rules(string selectorPart)
        => Regex.Matches(Section(), @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Select(m => (m.Groups["sel"].Value.Trim(), m.Groups["body"].Value))
            .Where(r => r.Item1.Contains(selectorPart, StringComparison.Ordinal))
            .ToList();

    [Fact]
    public void Press_effect_uses_spring_token()
    {
        Assert.Contains(Rules(":active"), r => r.Body.Contains("scale("));
        Assert.Contains(Rules(".mud-button-root"), r => r.Body.Contains("transform 200ms var(--noose-feder)"));
    }

    [Fact]
    public void Press_rules_keep_the_motion_exclusions()
    {
        string[] exclusions = [":not(.mud-switch-base)", ":not(.mud-fab-menu-button)", ":not(.mud-fab-menu-item)"];
        var press = Rules(".mud-button-root").Concat(Rules(".mud-icon-button"))
            .Where(r => r.Body.Contains("transform 200ms var(--noose-feder)") || r.Body.Contains("scale(0.94")).ToList();
        Assert.NotEmpty(press);
        foreach (var (selector, _) in press)
            foreach (var part in selector.Split(','))
            {
                foreach (var e in exclusions)
                    Assert.True(part.Contains(e, StringComparison.Ordinal), $"{part.Trim()[..40]} fehlt {e}");
            }
    }

    [Fact]
    public void Tooltip_motion_is_calm()
    {
        var tips = Rules(".noose-tip").Concat(Rules(".mud-tooltip")).ToList();
        Assert.NotEmpty(tips);
        foreach (var (selector, body) in tips)
        {
            foreach (Match p in Regex.Matches(body, @"(?<![\w-])([a-z-]+)\s*:"))
                Assert.True(p.Groups[1].Value is "opacity" or "transform" or "transition" or "animation", $"{selector}: {p.Groups[1].Value}");
            if (selector.Contains(".mud-tooltip", StringComparison.Ordinal)) Assert.DoesNotContain("transform", body);
            if (body.Contains("transition") || body.Contains("animation")) Assert.Contains("var(--noose-feder-ruhig)", body);
        }
    }

    private static readonly string[] OverlayParts = [".mud-dialog", ".mud-popover", ".mud-snackbar"];

    [Fact]
    public void Overlay_rules_live_in_fluidity_section()
    {
        var css = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));
        var start = css.IndexOf("/* === Fluidity === */", StringComparison.Ordinal);
        var end = css.IndexOf("/* === Handy-Ansicht === */", StringComparison.Ordinal);
        var outside = Regex.Replace(css[..start] + css[end..], @"/\*.*?\*/", "", RegexOptions.Singleline);

        var offenders = Regex.Matches(outside, @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Where(m => OverlayParts.Any(p => m.Groups["sel"].Value.Contains(p, StringComparison.Ordinal))
                        && Regex.IsMatch(m.Groups["body"].Value, @"(?<![\w-])animation\s*:"))
            .Select(m => m.Groups["sel"].Value.Trim())
            .ToList();
        Assert.Empty(offenders);

        foreach (var part in OverlayParts)
            Assert.Contains(Rules(part), r => r.Body.Contains("animation:", StringComparison.Ordinal));
    }

    private static string Body(string selector)
        => Rules(selector).Single(r => r.Selector == selector).Body;

    [Fact]
    public void Dialog_and_dropdown_follow_the_level_while_the_snackbar_is_fixed()
    {
        Assert.Contains("var(--noose-fluss-dialog) var(--noose-feder)", Body(".mud-dialog:not(.noose-nachbild)"));

        var dropdown = Rules(".mud-popover.mud-popover-open:not(").Single(r => r.Body.Contains("noose-menue-klappt", StringComparison.Ordinal));
        Assert.Contains("var(--noose-fluss-menue) var(--noose-feder)", dropdown.Body);
        foreach (var excluded in new[] { "[class*=\"mud-tooltip\"]", ".noose-nachbild" })
            Assert.Contains(excluded, dropdown.Selector);

        var snackbar = Body(".mud-snackbar:not(.noose-nachbild)");
        Assert.DoesNotContain("--noose-fluss", snackbar);
        Assert.Matches(@"\b\d{3}ms\b", snackbar);
    }

    [Fact]
    public void Dialog_blur_is_krass_only_and_clone_is_inert()
    {
        var blur = Rules(".mud-overlay-scrim").Single(r => r.Body.Contains("backdrop-filter: blur(4px)", StringComparison.Ordinal));
        Assert.Contains(":not([data-fluid=mittel])", blur.Selector);

        var ghost = Rules(".noose-nachbild").Single(r => r.Body.Contains("noose-nachbild-aus", StringComparison.Ordinal)).Body;
        Assert.Contains("pointer-events: none", ghost);
        Assert.Matches(@"noose-nachbild-aus 1[0-8]0ms", ghost);
    }

    [Fact]
    public void Fluidity_section_uses_only_the_animation_shorthand()
        => Assert.DoesNotContain("animation-timing-function", Section(), StringComparison.Ordinal);
}
