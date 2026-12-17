using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The fluidity script is loaded by asset, honours no reduced-motion query, and the level is set before first paint.</summary>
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
}
