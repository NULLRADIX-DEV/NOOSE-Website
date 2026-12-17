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
    public void Goo_filters_exist_once_in_the_body()
    {
        var app = Read(Path.Combine("Components", "App.razor"));
        var body = app[app.IndexOf("<body>", StringComparison.Ordinal)..];

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(body, "id=\"noose-goo-m\""));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(body, "id=\"noose-goo-k\""));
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
    public void Click_lets_page_handlers_run_before_a_page_change()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js")).Replace("\r\n", "\n");
        var start = script.IndexOf("document.addEventListener('click', function (e) {\n        if (e.defaultPrevented", StringComparison.Ordinal);
        var end = script.IndexOf("function takeRow(", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "Klick-Handler fehlt");
        var click = script[start..end];

        Assert.Single(Regex.Matches(click, @"safeBegin\("));
        Assert.True(click.IndexOf("window.setTimeout(function () {", StringComparison.Ordinal) < click.IndexOf("safeBegin(", StringComparison.Ordinal),
            "der Seitenwechsel startet vor den Seiten-Handlern");
        Assert.Contains("if (intent !== hint || e.defaultPrevented) { return; }", click);
        Assert.True(click.IndexOf("if (a) { return; }", StringComparison.Ordinal) is > 0 and var i && i < click.IndexOf("safeBegin(", StringComparison.Ordinal),
            "ein nativer Link startet keinen Seitenwechsel");
        Assert.Contains("var INTENT_MAX = 1000;", script);
        Assert.Contains("return hint.row && hint.row.isConnected ? hint.row : null;", script);

        var push = script[script.IndexOf("history.pushState = function", StringComparison.Ordinal)..];
        push = push[..push.IndexOf("};", StringComparison.Ordinal)];
        Assert.Contains("var row = takeRow(currentPath);", push);
        Assert.Contains("if (currentPath !== from) { safeBegin(from, currentPath, row); }", push);
    }

    [Fact]
    public void Badges_carry_the_number_marker()
    {
        foreach (var file in new[] { "NavBadgeChip.razor", "NotificationBell.razor" })
            Assert.Contains("data-fluid-zahl", Read(Path.Combine("Components", "Layout", file)));

        var rail = Read(Path.Combine("Components", "Common", "Shared", "RecordSectionRail.razor"));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(rail, "data-fluid-zahl").Count);
    }

    private static string SnackAndBellCode(string script)
    {
        var start = script.IndexOf("var SNACK_OUT = ", StringComparison.Ordinal);
        var end = script.IndexOf("function enterRows(", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "snackbar and bell code not before the rows");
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
        Assert.Contains("var BELL_TIME = 800;", code);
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
    public void Row_entry_stays_within_its_limits()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Contains("var ROW_STEP = 30;", script);
        Assert.Contains("var ROW_MAX = 8;", script);
        Assert.Contains("var ROW_TOTAL = 280;", script);
        Assert.Contains("duration: ROW_TOTAL - delay", script);
        Assert.Contains("var ROW_FADE = 120;", script);
        Assert.Contains("inPrint(", script);
    }

    [Fact]
    public void MainLayout_reports_page_ready()
    {
        var layout = Read(Path.Combine("Components", "Layout", "MainLayout.razor"));
        var ready = Read(Path.Combine("Components", "Layout", "FluidPageReady.razor"));
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Contains("<FluidPageReady Path=\"@CurrentLocation.Path\" />", layout);
        Assert.Contains("noose-seite-inhalt", layout);
        Assert.Contains("OnAfterRenderAsync", ready);
        Assert.Contains("\"nooseFluid.pageReady\"", ready);
        Assert.Contains("pageReady: pageReady,", script);
        Assert.DoesNotContain("pageReady: noop", script);
    }

    [Fact]
    public void Every_layout_but_print_reports_page_ready()
    {
        // status shell nests
        string[] exempt = ["PrintLayout.razor", "StatusPageLayout.razor"];
        var layouts = Directory.EnumerateFiles(Path.Combine(ProjectDir(), "Components"), "*.razor", SearchOption.AllDirectories)
            .Where(p => File.ReadAllText(p).Contains("@inherits LayoutComponentBase", StringComparison.Ordinal))
            .ToList();

        Assert.Contains(layouts, p => Path.GetFileName(p) == "MainLayout.razor");
        var offenders = layouts
            .Where(p => !exempt.Contains(Path.GetFileName(p)) && !File.ReadAllText(p).Contains("<FluidPageReady Path=", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Empty(offenders);
        Assert.DoesNotContain("FluidPageReady", Read(Path.Combine("Components", "Layout", "PrintLayout.razor")));

        var absolute = layouts.Where(p => File.ReadAllText(p).Contains("<FluidPageReady Path=\"@Nav.Uri\"", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Empty(absolute);
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        Assert.Contains("try { p = new URL(p, location.href).pathname; }", script);
        Assert.Contains("p.charAt(0) !== '/') { p = '/' + p; }", script);
    }

    [Fact]
    public void Eintauchen_prefers_the_real_head()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var css = Read(Path.Combine("wwwroot", "app.css"));

        Assert.Contains("querySelector('.noose-aktenkopf:not([aria-busy])')", script);
        Assert.Contains("|| (late ? content().querySelector('.noose-aktenkopf') : null)", script);
        Assert.Contains("window.setTimeout(function () { settle(state, true); }, WAIT_MAX);", script);
        Assert.Contains("if (a.animationName !== 'noose-eintritt') { return; }", script);
        Assert.Contains("html.noose-eintauchen .noose-aktenkopf.noose-eintritt {\n        animation: none;", css.Replace("\r\n", "\n"));
    }

    [Fact]
    public void Page_snapshot_stays_below_the_app_bar()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var css = Read(Path.Combine("wwwroot", "app.css")).Replace("\r\n", "\n");

        Assert.Contains("::view-transition-group(noose-seite) {\n        clip-path: inset(var(--noose-seite-kante, 0px) 0 -100vh 0);", css);
        Assert.Contains("document.querySelector('.mud-appbar')", script);
        Assert.Contains("root.style.setProperty('--noose-seite-kante'", script);
    }

    [Fact]
    public void Script_never_breaks_blazor_navigation()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(script, @"(?<!function )\bbegin\(").Count);
        Assert.Contains("try { begin(from, to, row); } catch (e) { /* ignore */ }", script);
        Assert.Contains("} finally {\n            if (state.resolve) { state.resolve(); }", script.Replace("\r\n", "\n"));
        Assert.Contains("if (vt && !vt.settled && currentPath !== from) { vt.to = currentPath; }", script);
        Assert.Contains("updateCallbackDone.then(noop, noop)", script);
        Assert.DoesNotContain("readyPath", script);
    }

    [Fact]
    public void Print_layout_opts_out_of_transitions()
    {
        var print = Read(Path.Combine("Components", "Layout", "PrintLayout.razor"));
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Contains("<div class=\"druck-seite\" data-fluid-aus>", print);
        Assert.Contains("!document.querySelector('[data-fluid-aus]')", script);
        Assert.Contains("/(^|\\/)druck$/.test(path)", script);
        Assert.Contains("path.indexOf('urkunden/') === 0", script);
        Assert.Contains("isPrint(to) || isPrint(from)", script);
    }

    [Fact]
    public void Page_change_never_waits_longer_than_250_ms()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));

        Assert.Contains("var WAIT_MAX = 250;", script);
        Assert.Contains("window.setTimeout(function () { settle(state, true); }, WAIT_MAX);", script);
        Assert.Contains("typeof document.startViewTransition === 'function'", script);
        Assert.Contains("state.transition.skipTransition()", script);
        var outsideDrops = script.Replace(DropsCode(script), "", StringComparison.Ordinal);
        Assert.DoesNotContain("preventDefault", outsideDrops);
        Assert.DoesNotContain("stopPropagation", script);

        var replace = script[script.IndexOf("history.replaceState = function", StringComparison.Ordinal)..];
        replace = replace[..replace.IndexOf("};", StringComparison.Ordinal)];
        Assert.DoesNotContain("begin(", replace);
    }

    private static string DropsCode(string script)
    {
        var start = script.IndexOf("var DROP_LEVEL = {", StringComparison.Ordinal);
        var end = script.IndexOf("var WAIT_MAX = 250;", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "drop code not before the page change");
        return script[start..end];
    }

    [Fact]
    public void Drops_are_wired_and_clean_up()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var drops = DropsCode(script);

        Assert.Contains("attachDrops: attachDrops,", script);
        Assert.Contains("detachDrops: detachDrops,", script);
        Assert.DoesNotContain("attachDrops: noop", script);
        // removable listeners only
        Assert.Equal(0, System.Text.RegularExpressions.Regex.Matches(drops, @"(?<!target)\.addEventListener\(").Count);
        Assert.Contains("st.off.forEach(function (f) { f(); });", drops);
        Assert.Contains("st.observer.disconnect();", drops);
        Assert.Contains("window.clearTimeout(st.timer);", drops);
        Assert.Contains("var DROP_CLOSE = 300;", drops);
        Assert.Contains("if (e.pointerType !== 'mouse') { return; }", drops);
        // survives re-renders
        Assert.DoesNotContain("d.el.classList", drops);
        Assert.Contains("d.el.toggleAttribute('data-tropfen-da', st.open && rest < 8);", drops);
        Assert.Contains("placeField(st, targets.length ? f : null);", drops);
        Assert.Contains("var away = !host.contains(e.target) || e.target === st.field;", drops);
    }

    [Fact]
    public void Closed_drops_leave_the_tab_order()
    {
        var drops = DropsCode(Read(Path.Combine("wwwroot", "js", "fluid.js")));

        Assert.Contains("st.list.setAttribute('inert', '');", drops);
        Assert.Contains("st.list.setAttribute('aria-hidden', 'true');", drops);
        Assert.Contains("b.tabIndex = -1;", drops);
        Assert.Contains("st.trig.setAttribute('aria-expanded', 'false');", drops);
        Assert.Contains("if (inside || focusTrigger) { st.trig.focus(); }", drops);
        // arrow keys only
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(drops, "preventDefault"));
        Assert.Contains("if (!st.open || DROP_KEYS.indexOf(e.key) < 0) { return; }", drops);
    }

    [Fact]
    public void Quick_create_drops_open_upward_at_mittel()
    {
        var drops = DropsCode(Read(Path.Combine("wwwroot", "js", "fluid.js")));

        Assert.Contains("up: host.getAttribute('data-tropfen-richtung') === 'oben',", drops);
        Assert.Contains("return DROP_LEVEL[st.fixed || level()];", drops);
        Assert.DoesNotContain("DROP_LEVEL[level()]", drops);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(drops, @"var cfg = dropCfg\(st\);").Count);
        // upward beats phone
        var up = drops.IndexOf("if (st.up) {", StringComparison.Ordinal);
        Assert.True(up > 0 && up < drops.IndexOf("phoneQuery.matches", StringComparison.Ordinal));
        Assert.Contains("targets.push({ x: 0, y: -((i + 1) * rise + 4 + lead) });", drops);
        // below app bar
        Assert.Contains("var space = hr.top - (bar ? bar.getBoundingClientRect().bottom : 0) - DROP_GAP - 4;", drops);
        Assert.Contains("var rise = Math.max(DROP_D + 4, Math.min(step, space / Math.max(n, 1)));", drops);

        var host = Read(Path.Combine("Components", "Common", "Shared", "ActionDrops.razor"));
        Assert.Contains("data-tropfen-richtung=\"@Direction\" data-tropfen-stufe=\"@Level\"", host);
        var quick = Read(Path.Combine("Components", "Common", "Shared", "QuickCreateButton.razor"));
        Assert.Contains("Direction=\"oben\" Level=\"mittel\"", quick);
        Assert.Contains("<ErrorContent />", quick);
    }

    [Fact]
    public void Quick_markup_in_the_phone_test_matches_the_components()
    {
        var test = File.ReadAllText(Path.Combine(ProjectDir(), "..", "NOOSE-Website.E2E", "FluidTests.cs"));
        var markup = Regex.Match(test, "QuickMarkup = \"\"\"(?<m>.*?)\"\"\";", RegexOptions.Singleline).Groups["m"].Value;
        Assert.False(string.IsNullOrWhiteSpace(markup), "QuickMarkup fehlt in FluidTests.cs");
        var drops = Read(Path.Combine("Components", "Common", "Shared", "ActionDrops.razor"));
        var drop = Read(Path.Combine("Components", "Common", "Shared", "ActionDrop.razor"));
        var quick = Read(Path.Combine("Components", "Common", "Shared", "QuickCreateButton.razor"));
        drops = drops[..drops.IndexOf("@code", StringComparison.Ordinal)];

        static List<string> Classes(string text) => Regex.Matches(text, @"\bnoose-tropfen(?:-[a-z]+)?\b")
            .Select(m => m.Value).Distinct().ToList();
        var injected = Classes(markup);
        Assert.Contains("? \"noose-tropfen\" : \"noose-tropfen \" + Class", Read(Path.Combine("Components", "Common", "Shared", "ActionDrops.razor")));
        List<string> host = ["noose-tropfen", .. Classes(drops)];
        Assert.Equal(host, injected.Take(host.Count));
        string[] menuOnly = ["noose-tropfen-an", "noose-tropfen-menue"];
        Assert.Equal(Classes(drop).Except(menuOnly).Order(), injected.Skip(host.Count).Order());

        // root attributes
        Assert.Contains("data-tropfen-richtung=\"@Direction\" data-tropfen-stufe=\"@Level\"", drops);
        var root = Regex.Match(markup, "<div class=\"noose-tropfen (?<c>[^\"]+)\"[^>]*data-tropfen-richtung=\"(?<r>\\w+)\" data-tropfen-stufe=\"(?<s>\\w+)\">");
        Assert.True(root.Success, "Wurzel von QuickMarkup weicht ab");
        Assert.Contains($"Class=\"{root.Groups["c"].Value}\" Direction=\"{root.Groups["r"].Value}\" Level=\"{root.Groups["s"].Value}\"", quick);
        foreach (var part in new[] { "aria-haspopup=\"true\" aria-expanded=\"false\"", "role=\"menu\"", "aria-hidden=\"true\" inert" })
        {
            Assert.Contains(part, drops);
            Assert.Contains(part, markup);
        }

        var entries = Regex.Matches(markup, "href=\"(?<h>[^\"]+)\" aria-label=\"(?<l>[^\"]+)\" role=\"menuitem\"");
        Assert.Equal(4, entries.Count);
        foreach (Match e in entries)
            Assert.Contains($"Label=\"{e.Groups["l"].Value}\" Href=\"{e.Groups["h"].Value}\"", quick);
        Assert.Contains("role=\"menuitem\"", drop);
    }

    [Fact]
    public void Script_names_only_the_record_card()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var names = System.Text.RegularExpressions.Regex.Matches(script, @"'view-transition-name', '([\w-]+)'")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(["noose-akte"], names);
        Assert.Contains("el.style.removeProperty('view-transition-name')", script);

        // transition-only css names
        var css = Regex.Replace(Read(Path.Combine("wwwroot", "app.css")), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var named = Regex.Matches(css, @"(?<sel>[^{}]+)\{\s*view-transition-name:\s*(?<n>[\w-]+);\s*\}")
            .Select(m => $"{m.Groups["sel"].Value.Trim()} => {m.Groups["n"].Value}").ToList();
        Assert.Equal(["html.noose-uebergang .noose-seite-inhalt => noose-seite", "html.noose-uebergang .noose-schnell => noose-schnell"], named);
    }

    [Fact]
    public void Eintauchen_types_have_a_list_and_a_record_route()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var m = System.Text.RegularExpressions.Regex.Match(script, @"var LIST_TYPES = \[(?<v>[^\]]+)\];");
        Assert.True(m.Success);
        var types = m.Groups["v"].Value.Split(',').Select(t => t.Trim().Trim('\'')).ToList();
        Assert.Equal(8, types.Count);

        var pages = Directory.EnumerateFiles(Path.Combine(ProjectDir(), "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Select(File.ReadAllText).ToList();
        foreach (var type in types)
        {
            Assert.Contains(pages, p => p.Contains($"@page \"/{type}\"", StringComparison.Ordinal) && p.Contains("<MudDataGrid", StringComparison.Ordinal));
            Assert.Contains(pages, p => p.Contains($"@page \"/{type}/{{Id}}\"", StringComparison.Ordinal));
        }
    }
}
