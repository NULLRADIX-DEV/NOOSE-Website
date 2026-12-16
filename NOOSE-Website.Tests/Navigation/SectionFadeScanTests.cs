using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The rail fades new sections in and every control shares one hover and press feel.</summary>
public sealed class SectionFadeScanTests
{
    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Css() => File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));

    private static string Rail() => File.ReadAllText(Path.Combine(ProjectDir(), "Components", "Common", "Shared", "RecordSectionRail.razor"));

    private static string MotionSection()
    {
        var css = Css();
        return css[css.IndexOf("/* === Bewegung === */", StringComparison.Ordinal)..css.IndexOf("/* === Handy-Ansicht === */", StringComparison.Ordinal)];
    }

    [Fact]
    public void Content_keeps_its_key_per_section()
    {
        var rail = Rail();

        Assert.Matches(@"<div class=""[^""]*record-rail-content[^""]*""[^>]*@key=""Active\?\.Slug""", rail);
        Assert.Matches(@"<span class=""[^""]*record-rail-leiste-titel[^""]*""[^>]*@key=""Active\?\.Slug""", rail);
        Assert.Contains("noose-einblenden", rail);
        Assert.Contains("_switch.Switched", rail);
    }

    [Fact]
    public void Hover_block_uses_the_shared_tokens()
    {
        var css = Css();

        Assert.DoesNotContain(".15s", css);
        Assert.Matches(@"\.mud-button-root,[^{]*\.mud-icon-button,[^{]*\.mud-nav-link,[^{]*\.mud-table-row,[^{]*\.record-rail \.mud-button-root\s*\{[^}]*transition:[^;]*background-color var\(--noose-dauer\) var\(--noose-kurve\)[^;]*transform var\(--noose-dauer-druck\) var\(--noose-kurve\)", MotionSection());
    }

    [Fact]
    public void Press_feedback_is_transform_only()
    {
        var press = Regex.Match(MotionSection(), @"\.mud-button-root:not\(:disabled\):not\(\.mud-disabled\):active[^{]*\{(?<body>[^}]*)\}");

        Assert.True(press.Success, "Druck-Regel fehlt");
        var body = press.Groups["body"].Value.Trim();
        Assert.Equal("transform: scale(0.97);", body);
        Assert.Contains(".mud-icon-button:not(:disabled):not(.mud-disabled):active", MotionSection());
    }

    [Fact]
    public void Placeholders_never_move()
    {
        var rule = Regex.Match(MotionSection(), @"\.noose-platzhalter\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        Assert.DoesNotContain("animation", rule);
        Assert.DoesNotContain("transition", rule);
    }
}
