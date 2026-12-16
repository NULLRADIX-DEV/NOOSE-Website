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
    public void Fade_class_leaves_once_the_fade_ends()
    {
        var script = File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "js", "gleiter.js"));

        Assert.Matches(@"e\.animationName === 'noose-einblenden'\)\s*\{\s*e\.target\.classList\.remove\('noose-einblenden'\)", script);
        Assert.Contains("document.addEventListener('animationend', settleFade, true);", script);
        Assert.Contains("document.addEventListener('animationcancel', settleFade, true);", script);
        Assert.Contains("@Assets[\"js/gleiter.js\"]", File.ReadAllText(Path.Combine(ProjectDir(), "Components", "App.razor")));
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
        var press = Regex.Match(MotionSection(), @"\.mud-button-root:not\(:disabled\):not\(\.mud-disabled\)[^{]*:active[^{]*\{(?<body>[^}]*)\}");

        Assert.True(press.Success, "Druck-Regel fehlt");
        var body = press.Groups["body"].Value.Trim();
        Assert.Equal("transform: scale(0.97);", body);
        var selector = Regex.Match(MotionSection(), @"(?<s>\.mud-button-root:not[^{]*)\{[^}]*scale").Groups["s"].Value;
        Assert.Contains(".mud-icon-button:not(:disabled)", selector);

        foreach (var excluded in new[] { ":not(.mud-switch-base)", ":not(.mud-fab-menu-button)", ":not(.mud-fab-menu-item)", ":not(.record-rail .mud-button-root)", ":not(.noose-nav-rail .mud-icon-button)" })
        {
            Assert.Equal(2, Regex.Matches(selector, Regex.Escape(excluded)).Count);
        }
    }

    [Fact]
    public void Section_switch_is_wired_in_all_three_entry_points()
    {
        var rail = Rail();

        foreach (var method in new[] { "private async Task ActivateAsync", "public void Show", "private void OnLocationChanged|=> _ = InvokeAsync" })
        {
            var start = rail.IndexOf(method.Split('|')[0], StringComparison.Ordinal);
            if (start < 0) start = rail.IndexOf(method.Split('|')[1], StringComparison.Ordinal);
            Assert.True(start >= 0, method);
            Assert.Contains("SetActive(", rail[start..Math.Min(rail.Length, start + 400)]);
        }
    }

    [Fact]
    public void Placeholders_never_move()
    {
        var rule = Regex.Match(MotionSection(), @"\.noose-platzhalter\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        Assert.DoesNotContain("animation", rule);
        Assert.DoesNotContain("transition", rule);
    }
}
