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
        Assert.Contains("var ROW_TOTAL = 300;", script);
        Assert.Contains("duration: ROW_TOTAL - delay", script);
        Assert.Contains("var ROW_FADE = 120;", script);
        Assert.True((8 - 1) * 30 < 300);
        Assert.Contains("inPrint(", script);
    }
}
