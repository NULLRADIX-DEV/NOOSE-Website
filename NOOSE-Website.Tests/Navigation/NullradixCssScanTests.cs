using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NOOSE_Website.Components.Layout;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The design sheet equals its template, apart from a scope that keeps it off every other page.</summary>
public sealed class NullradixCssScanTests
{
    private const string MudMarker = "/* === MudBlazor === */";
    private const string RootScope = "html:has(.nr)";
    private const string PublicScope = "html:has(.nr[data-amt])";
    private const string Scope = ":where(.nr)";

    /// <summary>One rule: enclosing at-rules, selector list and declarations, whitespace normalised.</summary>
    private sealed record Rule(string Context, string Selectors, string Body);

    private static string TestDir([CallerFilePath] string here = "") => Path.GetDirectoryName(here)!;

    private static string Sheet(string name = "nullradix.css")
        => File.ReadAllText(Path.Combine(TestDir(), "..", "..", "NOOSE-Website", "wwwroot", "nr", name));

    private static string Template(string name = "MockupCss.txt") => File.ReadAllText(Path.Combine(TestDir(), name));

    private static string Normalise(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static List<Rule> Rules(string css)
    {
        var rules = new List<Rule>();
        Walk(Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline), "", rules);
        return rules;
    }

    private static void Walk(string css, string context, List<Rule> rules)
    {
        var at = 0;
        while (true)
        {
            var open = css.IndexOf('{', at);
            if (open < 0) break;

            var depth = 1;
            var end = open + 1;
            for (; end < css.Length; end++)
            {
                if (css[end] == '{') depth++;
                else if (css[end] == '}' && --depth == 0) break;
            }

            Assert.True(end < css.Length, "Ungeschlossene Klammer");
            var prelude = Normalise(css[at..open]);
            var body = css[(open + 1)..end];
            if (prelude.StartsWith("@media", StringComparison.Ordinal)) Walk(body, prelude, rules);
            else rules.Add(new Rule(context, prelude, Normalise(body)));
            at = end + 1;
        }
    }

    /// <summary>Splits a selector list at commas outside of parentheses.</summary>
    private static List<string> Selectors(string list)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        foreach (var c in list)
        {
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;

            if (c == ',' && depth == 0)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        parts.Add(current.ToString().Trim());
        return parts;
    }

    /// <summary>The one transform from template selector to scoped selector.</summary>
    private static string Scoped(string selector)
    {
        if (selector is ":root" or "html") return RootScope;
        if (Regex.IsMatch(selector, @"^body(?![\w-])")) return $"{RootScope} {selector}";
        if (Regex.IsMatch(selector, @"^\[data-(view=|breit\]|gross\]|amt\])") || Regex.IsMatch(selector, @"^\.calm(?![\w-])"))
            return Scope + selector;
        return $"{Scope} {selector}";
    }

    private static bool IsAtRule(Rule rule) => rule.Selectors.StartsWith('@');

    private static List<Rule> ScopedRules(string template)
        => Rules(template)
            .Where(r => r.Selectors != "@font-face")
            .Select(r => IsAtRule(r) ? r : r with { Selectors = string.Join(", ", Selectors(r.Selectors).Select(Scoped)) })
            .ToList();

    [Theory]
    [InlineData("nullradix.css")]
    [InlineData("weitere.css")]
    [InlineData("amt.css")]
    public void Every_rule_sits_under_the_scope(string name)
    {
        var css = Sheet(name);
        Assert.DoesNotContain("@font-face", css);

        var offenders = Rules(css)
            .Where(r => !IsAtRule(r))
            .SelectMany(r => Selectors(r.Selectors))
            .Where(s => !s.StartsWith(RootScope, StringComparison.Ordinal) && !s.StartsWith(Scope, StringComparison.Ordinal)
                && !(name == "amt.css" && s.StartsWith(PublicScope, StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void No_word_is_parted_by_a_hyphen()
    {
        foreach (var name in new[] { "nullradix.css", "weitere.css", "amt.css", Path.Combine("..", "app.css") })
        {
            Assert.DoesNotMatch(@"hyphens:\s*auto", Sheet(name));
        }
    }

    [Fact]
    public void A_name_two_parts_share_says_its_element()
    {
        var css = Sheet();

        Assert.DoesNotMatch(@"(?<!ol|details)\.schrittfolge", css);
        Assert.DoesNotMatch(@"\.felder \{ display: grid", css);
        Assert.Single(Regex.Matches(css, @"\.zeilen li:has\(> \.menu\)"));
    }

    [Fact]
    public void An_answer_field_outweighs_the_height_of_the_editor()
        => Assert.Contains("html:has(.nr) :is(.antwortfeld, .aendern) .ql-container .ql-editor { min-height: 4.5rem; max-height: 9rem;", Sheet());

    [Fact]
    public void Only_token_colours_appear()
    {
        var rules = Rules(Sheet()).Concat(Rules(Sheet("weitere.css"))).Concat(Rules(Sheet("amt.css"))).ToList();
        var tokens = rules.Where(r => r.Selectors == RootScope && r.Body.Contains("--void:", StringComparison.Ordinal)).ToList();
        Assert.Single(tokens);

        var offenders = rules.Except(tokens)
            .Where(r => Regex.IsMatch(r.Body, @"#[0-9a-fA-F]{3,8}(?![\w-])"))
            .Select(r => r.Selectors)
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Sheet_equals_the_mockup_apart_from_scope()
    {
        var css = Sheet();
        var marker = css.IndexOf(MudMarker, StringComparison.Ordinal);
        Assert.True(marker >= 0, $"Abschnitt {MudMarker} fehlt");

        var expected = ScopedRules(Template());

        Assert.NotEmpty(expected);
        Assert.Equal(expected, Rules(css[..marker]));
    }

    [Fact]
    public void Further_sheet_equals_the_mockup_apart_from_scope()
    {
        var css = Sheet("weitere.css");
        var marker = css.IndexOf("/* === App === */", StringComparison.Ordinal);
        Assert.True(marker >= 0, "Abschnitt App fehlt");

        var expected = ScopedRules(Template("MockupWeitereCss.txt"));

        Assert.NotEmpty(expected);
        Assert.Equal(expected, Rules(css[..marker]));
    }

    [Fact]
    public async Task Font_faces_match_the_mockup()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<NullradixFonts>()).ToHtmlString());

        var expected = Rules(Template())
            .Where(r => r.Selectors == "@font-face")
            .Select(r => Regex.Replace(r.Body, @"url\(""fonts/(?<name>[\w-]+)\.woff2""\)", "url(lib/${name}/${name}.woff2)"))
            .ToList();
        var actual = Rules(Regex.Match(html, @"<style>(?<css>.*)</style>", RegexOptions.Singleline).Groups["css"].Value)
            .Select(r => r.Body)
            .ToList();

        Assert.Equal(3, expected.Count);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(NullradixFonts.DisplayPath)]
    [InlineData(NullradixFonts.BodyPath)]
    [InlineData(NullradixFonts.LabelPath)]
    public void Fonts_are_woff2_and_carry_their_licence(string font)
    {
        var path = Path.Combine(TestDir(), "..", "..", "NOOSE-Website", "wwwroot", font);
        var bytes = File.ReadAllBytes(path);

        Assert.Equal("wOF2", Encoding.ASCII.GetString(bytes, 0, 4));
        var licence = File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "OFL.txt"));
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", licence);
        Assert.StartsWith("Copyright ", licence);
    }
}
