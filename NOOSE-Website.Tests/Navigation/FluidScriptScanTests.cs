using System.Runtime.CompilerServices;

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
    public void Badges_carry_the_number_marker()
    {
        foreach (var file in new[] { "NavBadgeChip.razor", "NotificationBell.razor" })
            Assert.Contains("data-fluid-zahl", Read(Path.Combine("Components", "Layout", file)));

        var rail = Read(Path.Combine("Components", "Common", "Shared", "RecordSectionRail.razor"));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(rail, "data-fluid-zahl").Count);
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
        Assert.Contains("window.setTimeout(function () { settle(state); }, WAIT_MAX);", script);
        Assert.Contains("typeof document.startViewTransition === 'function'", script);
        Assert.Contains("state.transition.skipTransition()", script);
        Assert.DoesNotContain("preventDefault", script);
        Assert.DoesNotContain("stopPropagation", script);

        var replace = script[script.IndexOf("history.replaceState = function", StringComparison.Ordinal)..];
        replace = replace[..replace.IndexOf("};", StringComparison.Ordinal)];
        Assert.DoesNotContain("begin(", replace);
    }

    [Fact]
    public void Script_names_only_the_record_card()
    {
        var script = Read(Path.Combine("wwwroot", "js", "fluid.js"));
        var names = System.Text.RegularExpressions.Regex.Matches(script, @"'view-transition-name', '([\w-]+)'")
            .Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(["noose-akte"], names);
        Assert.Contains("el.style.removeProperty('view-transition-name')", script);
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
