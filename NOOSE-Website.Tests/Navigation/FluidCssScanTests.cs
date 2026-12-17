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
        Assert.Contains(Rules(".mud-button-root"), r => r.Body.Contains("transform 500ms var(--noose-feder)"));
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
        var rules = Rules(".noose-tip").Concat(Rules(".mud-tooltip")).Concat(Rules(".mud-chip")).ToList();
        Assert.NotEmpty(rules);
        foreach (var (selector, body) in rules)
        {
            foreach (Match p in Regex.Matches(body, @"(?<![\w-])([a-z-]+)\s*:"))
            {
                var name = p.Groups[1].Value;
                Assert.True(name is "opacity" or "transform" or "transition", $"{selector}: {name}");
            }
            if (body.Contains("transition")) Assert.Contains("var(--noose-feder-ruhig)", body);
        }
    }
}
