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
    public void Flying_drops_never_take_clicks()
    {
        var css = Regex.Replace(File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css")), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var open = Regex.Matches(css, @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Where(m => Regex.IsMatch(m.Groups["body"].Value, @"pointer-events:\s*auto"))
            .SelectMany(m => m.Groups["sel"].Value.Split(','))
            .Select(s => s.Trim())
            .Where(s => s.Contains("noose-tropfen-eintrag", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(open);
        Assert.All(open, s => Assert.Contains("[data-tropfen-da]", s));
    }

    [Fact]
    public void Press_effect_uses_spring_token()
    {
        Assert.Contains(Rules(":active"), r => r.Body.Contains("scale("));
        Assert.Contains(Rules(".mud-button-root"), r => r.Body.Contains("transform 500ms var(--noose-feder)"));
    }

    [Fact]
    public void Press_rules_keep_the_motion_exclusions()
    {
        string[] exclusions = [":not(.record-rail .mud-button-root)", ":not(.noose-nav-rail .mud-icon-button)", ":not(.mud-switch-base)", ":not(.mud-fab-menu-button)", ":not(.mud-fab-menu-item)"];
        var press = Rules(".mud-button-root").Concat(Rules(".mud-icon-button"))
            .Where(r => r.Body.Contains("transform 500ms var(--noose-feder)") || r.Body.Contains("scale(0.94")).ToList();
        Assert.NotEmpty(press);
        foreach (var (selector, _) in press)
            foreach (var part in selector.Split(','))
            {
                var isButton = part.Contains(".mud-button-root", StringComparison.Ordinal);
                foreach (var e in exclusions.Where(e => isButton || !e.Contains("record-rail")))
                    Assert.True(part.Contains(e, StringComparison.Ordinal), $"{part.Trim()[..40]} fehlt {e}");
            }
    }

    [Fact]
    public void Menu_motion_is_scoped_to_the_header_menu()
    {
        Assert.DoesNotContain(Rules(".mud-menu-list"), r => r.Selector.Split(',').Any(s => s.Contains(".mud-menu-list", StringComparison.Ordinal) && !s.Contains(".noose-kopfmenue-popover", StringComparison.Ordinal)));
        var rules = Rules(".noose-kopfmenue-popover");
        Assert.NotEmpty(rules);
        Assert.Contains(".noose-kopfmenue-liste", rules[0].Selector);
        var razor = File.ReadAllText(Path.Combine(ProjectDir(), "Components", "Common", "Shared", "HeaderMenu.razor"));
        Assert.Contains("PopoverClass=\"noose-kopfmenue-popover\"", razor);
    }

    [Fact]
    public void Busy_save_button_is_excluded_from_the_press_rule_and_stays_clickable()
    {
        var busy = Rules(".noose-speichert .mud-button-filled-primary").Single(r => r.Body.Contains("opacity"));
        Assert.DoesNotContain("pointer-events", busy.Body);
        Assert.Contains(Rules(".mud-button-root"), r => r.Selector.Contains(":not(.noose-speichert .mud-button-filled-primary)"));
    }

    [Fact]
    public void Save_states_exist()
    {
        var section = Section();
        var razor = File.ReadAllText(Path.Combine(ProjectDir(), "Components", "Common", "Shared", "FormActions.razor"));
        foreach (var name in new[] { "noose-speichert", "noose-gespeichert" })
        {
            Assert.Contains("." + name, section);
            Assert.Contains(name, razor);
        }
    }


    [Fact]
    public void Tooltip_and_chip_motion_is_calm()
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

        var chips = Rules(".mud-chip");
        Assert.NotEmpty(chips);
        foreach (var (selector, body) in chips)
        {
            Assert.DoesNotContain("transform", body);
            foreach (Match p in Regex.Matches(body, @"(?<![\w-])([a-z-]+)\s*:"))
                Assert.True(p.Groups[1].Value == "transition", $"{selector}: {p.Groups[1].Value}");
            Assert.Contains("background-color 200ms", body);
        }
    }

    [Fact]
    public void Quick_create_is_mittel_and_fixed()
    {
        var goo = Rules(".noose-schnell").Where(r => r.Body.Contains("filter:", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(goo);
        Assert.All(goo, r => Assert.Contains("url(#noose-goo-m)", r.Body));
        Assert.Contains(goo, r => r.Selector.Contains("[data-fluid=mittel]", StringComparison.Ordinal));
        Assert.Contains(goo, r => r.Selector.Split(',').Any(s => !s.Contains("[data-fluid", StringComparison.Ordinal)));
        Assert.DoesNotContain(Rules(".noose-schnell"), r => r.Body.Contains("noose-goo-k", StringComparison.Ordinal));
        Assert.Contains("position: fixed", Body(".noose-tropfen.noose-schnell"));
        Assert.DoesNotContain(Rules(".noose-schnell"), r => r.Selector.Contains(".glossar", StringComparison.Ordinal));

        // phone only
        var css = Regex.Replace(File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css")), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var hide = Regex.Matches(css, @"@media screen and \(max-width: 599\.98px\) \{\s*body:has\(\.dokument-html \.glossar:is\(:hover, :focus\)\) \.noose-schnell \{\s*visibility: hidden;\s*\}\s*\}");
        Assert.Single(hide);
        Assert.Single(Regex.Matches(css, @"\.glossar[^{}]*\.noose-schnell"));
    }

    [Fact]
    public void Quick_create_holds_still_during_page_changes()
    {
        Assert.Contains("view-transition-name: noose-schnell;", Body("html.noose-uebergang .noose-schnell"));
        var group = Body("::view-transition-group(noose-schnell)");
        Assert.Contains("animation: none;", group);
        Assert.Contains("z-index: 1;", group);
        var old = Body("::view-transition-old(noose-schnell)");
        Assert.Contains("animation: none;", old);
        Assert.Contains("opacity: 0;", old);
        Assert.Contains("animation: none;", Body("::view-transition-new(noose-schnell)"));
        Assert.Equal(
            ["::view-transition-group(noose-schnell)", "::view-transition-new(noose-schnell)", "::view-transition-old(noose-schnell)"],
            Regex.Matches(Section(), @"::view-transition-\w+\(noose-schnell\)").Select(m => m.Value).Order(StringComparer.Ordinal));
    }

    private static readonly string[] OverlayParts = [".mud-dialog", ".mud-popover", ".mud-snackbar", ".noose-palette"];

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

        foreach (var part in OverlayParts.Where(p => p != ".noose-palette"))
            Assert.Contains(Rules(part), r => r.Body.Contains("animation:", StringComparison.Ordinal));
        Assert.Contains(Rules(".noose-palette"), r => r.Body.Contains("animation:", StringComparison.Ordinal));
    }

    private static string Body(string selector)
        => Rules(selector).Single(r => r.Selector == selector).Body;

    [Fact]
    public void Dialog_and_dropdown_follow_the_level_while_bell_snackbar_and_palette_are_fixed()
    {
        Assert.Contains("var(--noose-fluss-dialog) var(--noose-feder)", Body(".mud-dialog:not(.noose-nachbild)"));

        var dropdown = Rules(".mud-popover.mud-popover-open:not(").Single(r => r.Body.Contains("noose-menue-klappt", StringComparison.Ordinal));
        Assert.Contains("var(--noose-fluss-menue) var(--noose-feder)", dropdown.Body);
        foreach (var excluded in new[] { ".noose-kopfmenue-popover", ".noose-glocke-popover", "[class*=\"mud-tooltip\"]", ".noose-nachbild" })
            Assert.Contains(excluded, dropdown.Selector);

        string[] fixedRules =
        [
            Body(".mud-popover.mud-popover-open.noose-glocke-popover:not(.noose-nachbild)"),
            Body(".mud-snackbar:not(.noose-nachbild)"),
            Body(".mud-dialog.noose-palette:not(.noose-nachbild)"),
        ];
        foreach (var body in fixedRules)
        {
            Assert.DoesNotContain("--noose-fluss", body);
            Assert.Matches(@"\b\d{3}ms\b", body);
        }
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

    [Fact]
    public void Every_skeleton_shimmers()
    {
        var root = Path.Combine(ProjectDir(), "Components");
        var bare = Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"<MudSkeleton[^>]*/>").Select(m => (f, m.Value)))
            .Where(x => !x.Value.Contains("noose-schimmer", StringComparison.Ordinal))
            .ToList();
        Assert.True(bare.Count == 0, string.Join(Environment.NewLine, bare.Select(x => x.f)));

        var rules = Rules(".noose-schimmer");
        Assert.NotEmpty(rules);
        // keeps text baseline
        Assert.Contains("overflow: clip;", rules.Single(r => r.Selector.EndsWith(".noose-schimmer", StringComparison.Ordinal)).Body);
        Assert.DoesNotContain(rules, r => r.Body.Contains("overflow: hidden", StringComparison.Ordinal));
        var streak = rules.Single(r => r.Selector.Contains("::after", StringComparison.Ordinal)).Body;
        Assert.Contains("var(--noose-fluss-schimmer) linear infinite", streak);
        var frames = Regex.Match(Section(), @"@keyframes noose-schimmer\s*\{(?<b>.*?\})\s*\}", RegexOptions.Singleline).Groups["b"].Value;
        Assert.Contains("transform", frames);
        Assert.DoesNotMatch(@"(?<![-\w])(width|height|left|top|background|margin|box-shadow)\s*:", frames);
    }

    [Fact]
    public void Tab_slider_and_rail_share_the_fluid_glide()
    {
        var slider = Rules(".mud-tab-slider");
        Assert.NotEmpty(slider);
        Assert.All(slider, r => Assert.Contains("var(--noose-fluss-gleiten) var(--noose-feder-ruhig)", r.Body));

        var pill = Rules(".noose-gleiter").Single(r => r.Selector == ".gleitet > .noose-gleiter");
        Assert.Contains("transform var(--noose-fluss-gleiten) var(--noose-feder-ruhig)", pill.Body);

        var stretch = Rules("::before").Single(r => r.Selector.Contains(".gleitet > .noose-gleiter", StringComparison.Ordinal) && r.Body.Contains("animation", StringComparison.Ordinal));
        Assert.Contains("noose-gleiter-dehnen var(--noose-fluss-gleiten)", stretch.Body);
        Assert.Contains("--noose-gleiter-dehnung: 1;", Rules("[data-fluid=mittel]").First(r => r.Body.Contains("--noose-gleiter-dehnung")).Body);
    }

    [Fact]
    public void Tab_panel_fade_only_runs_on_a_tab_switch()
    {
        var fade = Rules(".noose-reiter-neu").Where(r => r.Body.Contains("animation", StringComparison.Ordinal)).ToList();
        Assert.Single(fade);
        Assert.Contains(":not(.noose-eintritt):not(.noose-einblenden)", fade[0].Selector);
        Assert.Contains("var(--noose-fluss-eintritt)", fade[0].Body);
        Assert.DoesNotContain(Rules(".mud-tabs-panels"), r => r.Body.Contains("animation", StringComparison.Ordinal));
        Assert.DoesNotContain(".noose-reiter-wechsel", Section(), StringComparison.Ordinal);
        Assert.Contains(Rules(".record-rail-content"), r => r.Body.Contains("var(--noose-fluss-eintritt)", StringComparison.Ordinal) && !r.Body.Contains("420ms", StringComparison.Ordinal));
        Assert.Contains("var(--noose-fluss-eintritt)", Rules(".noose-eintritt").First(r => r.Body.Contains("animation", StringComparison.Ordinal)).Body);

        var script = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "js", "fluid.js"));
        Assert.Contains("new MutationObserver", script[script.IndexOf("function startTabSwitch", StringComparison.Ordinal)..]);
        Assert.Contains("r.addedNodes.forEach", script);
        Assert.Contains("attributeFilter: ['style', 'hidden']", script);
        Assert.Contains("classList.add('noose-reiter-neu')", script);
        Assert.DoesNotContain("noose-reiter-wechsel", script, StringComparison.Ordinal);
        Assert.Contains("var key = e.key || '';", script);
    }

    [Fact]
    public void Glide_fallback_outlasts_the_glide()
    {
        var css = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));
        var krass = double.Parse(Regex.Match(css, @":root\s*\{[^}]*--noose-fluss-gleiten:\s*(\d+)ms").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var script = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "js", "gleiter.js"));
        var fallback = double.Parse(Regex.Match(script, @"FALLBACK_MS\s*=\s*(\d+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(fallback > krass + 100, $"FALLBACK_MS {fallback} liegt nicht über {krass} ms plus 100");
    }
}
