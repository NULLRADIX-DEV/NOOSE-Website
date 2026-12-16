using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The group fold keeps its CSS contract and the accessibility anchors of the group buttons.</summary>
public sealed class NavFoldScanTests
{
    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Css() => File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));

    private static string Razor() => File.ReadAllText(Path.Combine(ProjectDir(), "Components", "Layout", "NavMenu.razor"));

    private static string MotionSection()
    {
        var css = Css();
        return css[css.IndexOf("/* === Bewegung === */", StringComparison.Ordinal)..css.IndexOf("/* === Handy-Ansicht === */", StringComparison.Ordinal)];
    }

    [Fact]
    public void Fold_container_is_a_grid_that_rests_at_one_row()
    {
        var section = MotionSection();

        Assert.Matches(@"\.noose-nav-faltung\s*\{[^}]*display:\s*grid;[^}]*grid-template-rows:\s*1fr;", section);
        Assert.Matches(@"\.noose-nav-faltung-innen\s*\{[^}]*overflow:\s*hidden;[^}]*min-height:\s*0;", section);
    }

    [Fact]
    public void Fold_keyframes_run_on_grid_rows_with_token_durations()
    {
        var section = MotionSection();

        Assert.Matches(@"@keyframes noose-auf\s*\{[^@]*grid-template-rows:\s*0fr[^@]*grid-template-rows:\s*1fr", section);
        Assert.Matches(@"@keyframes noose-zu\s*\{[^@]*grid-template-rows:\s*1fr[^@]*grid-template-rows:\s*0fr", section);
        Assert.Matches(@"\.noose-nav-faltung\.auf\s*\{[^}]*animation:\s*noose-auf var\(--noose-dauer\) var\(--noose-kurve\)", section);
        Assert.Matches(@"\.noose-nav-faltung\.zu\s*\{[^}]*animation:\s*noose-zu var\(--noose-dauer\) var\(--noose-kurve\)", section);
    }

    [Fact]
    public void Closing_body_is_inert_and_hidden_from_assistive_tech()
    {
        var razor = Razor();

        Assert.Contains("noose-nav-faltung", razor);
        Assert.Matches(@"inert=""@closing""", razor);
        Assert.Matches(@"aria-hidden=""@\(closing \? ""true"" : null\)""", razor);
    }

    [Fact]
    public void Both_group_buttons_keep_their_anchors()
    {
        var razor = Razor();

        Assert.Equal(2, Regex.Matches(razor, @"aria-expanded=""@\(open \? ""true"" : ""false""\)""").Count);
        Assert.Equal(2, Regex.Matches(razor, @"aria-controls=""@GroupId\(group\)""").Count);
        Assert.Contains("id=\"@GroupId(key)\"", razor);
    }
}
