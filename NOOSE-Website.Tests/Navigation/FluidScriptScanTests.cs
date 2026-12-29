using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Fluid script wiring in App.razor.</summary>
public sealed class FluidScriptScanTests
{
    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string relative) => File.ReadAllText(Path.Combine(ProjectDir(), relative));

    [Fact]
    public void App_loads_fluid_script_by_asset()
    {
        var app = Read(Path.Combine("Components", "App.razor"));

        Assert.Contains("@Assets[\"js/fluid.js\"]", app);
        Assert.DoesNotContain("fluid.js?v=", app);
        Assert.True(File.Exists(Path.Combine(ProjectDir(), "wwwroot", "js", "fluid.js")));
    }

    [Fact]
    public void Fluid_script_never_reads_reduced_motion()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.DoesNotContain("prefers-reduced-motion", script);
        Assert.DoesNotContain("reducedMotion", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Html_level_is_set_before_first_paint()
    {
        var app = Read(Path.Combine("Components", "App.razor"));
        var head = app[app.IndexOf("<head>", StringComparison.Ordinal)..app.IndexOf("</head>", StringComparison.Ordinal)];

        Assert.Contains("noose-fluid", head);
        Assert.Contains("data-fluid", head);
        Assert.Contains("<script>", head);
    }

    [Fact]
    public void Drops_glide_apart_without_goo()
    {
        var app = Read(Path.Combine("Components", "App.razor"));
        var css = Read(Path.Combine("wwwroot", "app.css"));

        Assert.DoesNotContain("noose-goo", app);
        Assert.DoesNotContain("noose-goo", css);
    }

    [Fact]
    public void Overlay_clone_is_inert_short_lived_and_skips_password_dialogs()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Contains("'noose-nachbild'", script);
        Assert.Contains("setAttribute('aria-hidden', 'true')", script);
        Assert.Contains("setAttribute('inert', '')", script);
        Assert.Contains("input[type=password]", script);
        Assert.Contains("s.pointerEvents = 'none'", script);
        Assert.Contains("setTimeout(function () { g.remove(); }, 180)", script);
        Assert.Contains("--noose-ursprung-x", script);
        Assert.Contains("iframe, video, audio, object, embed", script);
    }

    [Fact]
    public void Overlay_clone_is_built_off_the_click_path()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        // click refreshes rect
        Assert.Contains("tracked.forEach(function (info, el) { remember(el); });", script);
        Assert.Contains("if (info.snap !== undefined && (deep || info.dirty || !info.snap)) {", script);
        Assert.Contains("entries.forEach(function (e) { remember(e.target, true); });", script);
        Assert.Contains("if (tracked.has(e.target)) { remember(e.target, true); }", script);
        Assert.Contains("if (tracked.size) { markDirty(rec.target); }", script);
        Assert.Contains("childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class']", script);
        Assert.Contains("show(info.snap !== undefined ? place(info.snap, info.rect) : build(el, info.rect));", script);
        Assert.Equal(2, Regex.Matches(script, @"\.cloneNode\(").Count);

        var refresh = script[script.IndexOf("function refreshAll()", StringComparison.Ordinal)..script.IndexOf("function remember(", StringComparison.Ordinal)];
        Assert.DoesNotContain("copy(", refresh);
        Assert.DoesNotContain("build(", refresh);
    }

    [Fact]
    public void Clones_are_silent_and_a_moved_snackbar_keeps_still()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        var copy = script[script.IndexOf("function copy(el)", StringComparison.Ordinal)..script.IndexOf("function build(el, rect)", StringComparison.Ordinal)];
        Assert.Contains("g.querySelectorAll('[role], [aria-live], [aria-atomic]')", copy);
        Assert.Contains("n.removeAttribute('role');", copy);
        Assert.Contains("n.removeAttribute('aria-live');", copy);
        Assert.Contains("n.removeAttribute('aria-atomic');", copy);
        Assert.Contains("return rect ? place(copy(el), rect) : null;", script);

        var glide = script[script.IndexOf("function glideSnack(s)", StringComparison.Ordinal)..];
        var guard = glide.IndexOf("if (s.isConnected) { return; }", StringComparison.Ordinal);
        Assert.True(guard > 0 && guard < glide.IndexOf("snacks.delete(s);", StringComparison.Ordinal), "Rückkehrprüfung fehlt vor dem Klon");
    }

    [Fact]
    public void Badges_carry_the_number_marker()
    {
        Assert.Contains("data-fluid-zahl", Read(Path.Combine("Components", "Layout", "NotificationBell.razor")));

        var rail = Read(Path.Combine("Components", "Common", "Shared", "RecordSectionRail.razor"));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(rail, "data-fluid-zahl").Count);
    }

    private static string SnackAndBellCode(string script)
    {
        var start = script.IndexOf("var SNACK_OUT = ", StringComparison.Ordinal);
        var end = script.IndexOf("function markDirty(", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "snackbar and bell code not before the overlays");
        return script[start..end];
    }

    [Fact]
    public void Snackbar_glide_is_short_and_moves_only_transform_and_opacity()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var code = SnackAndBellCode(script);

        var outMs = int.Parse(Regex.Match(code, @"var SNACK_OUT = (\d+);").Groups[1].Value);
        Assert.InRange(outMs, 100, 300);
        var flowMs = int.Parse(Regex.Match(code, @"var SNACK_FLOW = (\d+);").Groups[1].Value);
        Assert.InRange(flowMs, 100, 900);
        Assert.Contains("{ opacity: 0, transform: 'translateY(24px) scale(0.94)' }", code);
        Assert.Contains("{ duration: SNACK_OUT, easing: 'ease-in', fill: 'forwards' }", code);
        Assert.Contains("setTimeout(function () { g.remove(); }, SNACK_OUT + 40);", code);
        Assert.Contains("composite: 'add'", code);
        Assert.Contains("var g = build(s, rect);", code);

        // keyframes stay compositor-only
        var frames = Regex.Matches(code, @"\.animate\(\s*\[(?<k>[^\]]*)\]", RegexOptions.Singleline);
        Assert.Equal(2, frames.Count);
        foreach (Match f in frames)
        {
            var props = Regex.Matches(f.Groups["k"].Value, @"(\w+):").Select(m => m.Groups[1].Value).Distinct();
            Assert.All(props, p => Assert.Contains(p, new[] { "opacity", "transform" }));
        }

        Assert.Contains("rec.target.id === 'mud-snackbar-container'", script);
        Assert.Contains("eachMatch(n, '.mud-snackbar', function (s) { if (snacks.has(s)) { glideSnack(s); } });", script);
        Assert.Contains("if (boxes) { boxes.forEach(function (box) { measureSnacks(box, true); }); }", script);
    }

    [Fact]
    public void Snackbar_hands_its_show_and_hide_to_the_fluid_layer()
    {
        var program = Read("Program.cs");

        Assert.Contains("config.SnackbarConfiguration.ShowTransitionDuration = 0;", program);
        Assert.Contains("config.SnackbarConfiguration.HideTransitionDuration = 0;", program);
    }

    [Fact]
    public void Bell_swings_only_when_a_live_count_rises()
    {
        var code = SnackAndBellCode(Read(Path.Combine("wwwroot", "js", "fluid.js")));

        Assert.Contains("var BELL_SWING = 18;", code);
        Assert.Contains("var BELL_TIME = 500;", code);
        Assert.Contains("if (!(now > before)) { return; }", code);
        Assert.Contains("var before = rings.has(el) ? rings.get(el) : now;", code);
        Assert.Contains("if (last) { last.cancel(); }", code);
        Assert.Contains("svg.style.transformOrigin = '50% 10%';", code);
        Assert.Contains("{ duration: BELL_TIME, easing: 'linear' }", code);
        Assert.Contains("Math.exp(-3 * t) * Math.sin(t * Math.PI * 5)", code);

        var bell = Read(Path.Combine("Components", "Layout", "NotificationBell.razor"));
        Assert.Contains("data-fluid-glocke=\"@_rings\"", bell);
        Assert.Single(Regex.Matches(bell, @"_rings\+\+"));
        Assert.Contains("var ready = !_load;", bell);
        Assert.Contains("if (ready && _unread > before)", bell);

        // not on load
        var init = bell[bell.IndexOf("OnInitializedAsync", StringComparison.Ordinal)..bell.IndexOf("private async Task LoadAsync", StringComparison.Ordinal)];
        Assert.DoesNotContain("_rings", init);
        var load = bell[bell.IndexOf("private async Task LoadAsync", StringComparison.Ordinal)..bell.IndexOf("private async Task OpenAsync", StringComparison.Ordinal)];
        Assert.DoesNotContain("_rings", load);
        var received = bell[bell.IndexOf("private void OnReceived", StringComparison.Ordinal)..];
        Assert.Contains("_rings++", received);
    }

    [Fact]
    public void Page_changes_appear_at_once()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var css = Read(Path.Combine("wwwroot", "app.css"));

        Assert.DoesNotContain("startViewTransition", script);
        Assert.DoesNotContain("history.pushState", script);
        Assert.DoesNotContain("view-transition", css);
        Assert.DoesNotContain("pageReady", script);
    }
}
