using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>UI motion animates cheap properties for 100 to 250 ms and ignores reduced-motion.</summary>
public sealed class MotionCssScanTests
{
    private const string MotionMarker = "/* === Bewegung === */";
    private const string MobileMarker = "/* === Handy-Ansicht === */";
    private const double MinMs = 100;
    private const double MaxMs = 250;

    private static readonly string[] AllowedProperties =
        ["opacity", "transform", "background-color", "color", "border-color", "outline-color", "grid-template-rows"];

    private static readonly string[] AllowedKeyframeProperties = ["opacity", "transform", "grid-template-rows"];

    private sealed record Source(string Name, string Text);

    private sealed record Item(string File, string Kind, string Declaration, List<string> Tokens);

    private sealed record Waiver(string File, string Property, string Snippet, string Reason);

    private static readonly Waiver[] PropertyWaivers =
    [
        new("ReconnectModal.razor.css", "display", "", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "overlay", "", "Reconnect dialog"),
        new("BarChartRace.razor", "width", "", "Task 4"),
        new("RatioMeter.razor", "width", "", "Task 4"),
        new("OrgChartPanel.razor.css", "box-shadow", "", "Task 4"),
        new("app.css", "width", ".2s", "Task 4"),
        new("app.css", "box-shadow", "box-shadow .15s", "Task 4"),
    ];

    private static readonly (string File, string Reason)[] DurationWaivers =
    [
        ("ReconnectModal.razor.css", "Reconnect dialog"),
        ("BarChartRace.razor", "Task 4"),
        ("RatioMeter.razor", "Task 4"),
        ("TestQuestionnaire.razor", "Restzeit pulse"),
    ];

    private static readonly (string File, string Reason)[] KeyframeWaivers =
    [
        ("ReconnectModal.razor.css", "Reconnect dialog"),
    ];

    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string StripCssComments(string text) => Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline);

    private static string StripRazorComments(string text) => Regex.Replace(text, @"@\*.*?\*@", "", RegexOptions.Singleline);

    private static string StripComments(string path, string text)
        => path.EndsWith(".razor", StringComparison.Ordinal) ? StripRazorComments(text) : StripCssComments(text);

    private static IEnumerable<string> Files(string pattern)
    {
        var dir = ProjectDir();
        return Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories)
            .Where(p => Path.GetRelativePath(dir, p).Replace('\\', '/') is var rel && !rel.StartsWith("obj/") && !rel.StartsWith("bin/"));
    }

    private static string AppCssText() => File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "app.css"));

    /// <summary>app.css, every scoped stylesheet and every component, comments removed.</summary>
    private static List<Source> StyleSources()
    {
        var files = Files("*.razor.css").Concat(Files("*.razor")).Append(Path.Combine(ProjectDir(), "wwwroot", "app.css"));
        return files.Select(p => new Source(Path.GetFileName(p), StripComments(p, File.ReadAllText(p)).Replace("@@", "@"))).ToList();
    }

    /// <summary>Splits at one separator outside of parentheses, so cubic-bezier and var() stay whole.</summary>
    private static List<string> Split(string text, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        foreach (var c in text)
        {
            if (c == '(') depth++;
            else if (c == ')') depth--;

            if (c == separator && depth == 0)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        parts.Add(current.ToString());
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
    }

    private static List<Item> Items(string kind)
    {
        var items = new List<Item>();
        foreach (var source in StyleSources())
        {
            foreach (Match m in Regex.Matches(source.Text, $@"(?<![\w-]){kind}\s*:\s*(?<v>[^;{{}}""]+)"))
            {
                var declaration = Regex.Replace(m.Groups["v"].Value, @"\s+", " ").Trim();
                if (declaration == "none") continue;
                items.AddRange(Split(declaration, ',').Select(part => new Item(source.Name, kind, declaration, Split(part, ' '))));
            }
        }

        return items;
    }

    /// <summary>The --noose-dauer tokens as declared in app.css, so tests never repeat the numbers.</summary>
    private static Dictionary<string, double> DurationTokens()
        => Regex.Matches(AppCssText(), @"(--noose-dauer[\w-]*)\s*:\s*([\d.]+)ms")
            .ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>The first time value of one transition or animation, in milliseconds; null when it has none.</summary>
    private static (double? Ms, string? Error) Duration(Item item, Dictionary<string, double> tokens)
    {
        double? first = null;
        foreach (var token in item.Tokens)
        {
            var time = Regex.Match(token, @"^(?<n>\d*\.?\d+)(?<u>ms|s)$");
            double? value = null;
            if (time.Success)
            {
                value = double.Parse(time.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture)
                        * (time.Groups["u"].Value == "s" ? 1000 : 1);
            }
            else if (token.StartsWith("var(", StringComparison.Ordinal))
            {
                var name = Regex.Match(token, @"^var\((--[\w-]+)\)$").Groups[1].Value;
                if (name == "--noose-kurve") continue;
                if (!tokens.TryGetValue(name, out var resolved)) return (null, $"unbekannte Variable {token}");
                value = resolved;
            }

            first ??= value;
        }

        return (first, null);
    }

    private static bool Waived(Item item, string property)
        => PropertyWaivers.Any(w => w.File == item.File && w.Property == property && item.Declaration.Contains(w.Snippet, StringComparison.Ordinal));

    private static string Describe(Item item) => $"{item.File}: {item.Kind}: {item.Declaration}";

    [Fact]
    public void No_reduced_motion_rule_except_the_portal_pulse()
    {
        var offenders = StyleSources().Where(s => s.Text.Contains("prefers-reduced-motion", StringComparison.Ordinal))
            .Select(s => s.Name).Distinct().ToList();
        offenders.AddRange(Directory.EnumerateFiles(Path.Combine(ProjectDir(), "wwwroot", "js"), "*.js", SearchOption.AllDirectories).Where(p => File.ReadAllText(p).Contains("prefers-reduced-motion", StringComparison.Ordinal))
            .Select(Path.GetFileName)!);

        Assert.Equal(["TestQuestionnaire.razor"], offenders);
    }

    [Fact]
    public void Razor_comment_stripping_never_removes_markup()
    {
        var offenders = Files("*.razor")
            .SelectMany(p => Regex.Matches(File.ReadAllText(p), @"@\*.*?\*@", RegexOptions.Singleline)
                .Where(m => Regex.IsMatch(m.Value, @"</[A-Za-z]|^\s*@(code|page|inject)\b", RegexOptions.Multiline))
                .Select(m => $"{Path.GetFileName(p)}: {m.Value[..Math.Min(40, m.Value.Length)]}"))
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Transitions_only_animate_allowed_properties()
    {
        var tokens = DurationTokens();
        var offenders = new List<string>();

        foreach (var item in Items("transition"))
        {
            var property = item.Tokens[0];
            if (AllowedProperties.Contains(property)) continue;
            if (property == "visibility" && Duration(item, tokens).Ms == 0) continue;
            if (!Waived(item, property)) offenders.Add($"{Describe(item)} animiert {property}");
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Keyframes_only_animate_opacity_and_transform_and_grid_rows()
    {
        var offenders = new List<string>();

        foreach (var source in StyleSources().Where(s => KeyframeWaivers.All(w => w.File != s.Name)))
        {
            foreach (Match m in Regex.Matches(source.Text, @"@keyframes\s+(?<name>[\w-]+)\s*\{"))
            {
                var depth = 1;
                var end = m.Index + m.Length;
                while (end < source.Text.Length && depth > 0)
                {
                    if (source.Text[end] == '{') depth++;
                    else if (source.Text[end] == '}') depth--;
                    end++;
                }

                var body = source.Text[(m.Index + m.Length)..end];
                foreach (Match property in Regex.Matches(body, @"(?<![\w-])([a-z][a-z-]*)\s*:"))
                {
                    if (!AllowedKeyframeProperties.Contains(property.Groups[1].Value))
                        offenders.Add($"{source.Name}: @keyframes {m.Groups["name"].Value} animiert {property.Groups[1].Value}");
                }
            }
        }

        Assert.Empty(offenders.Distinct());
    }

    [Fact]
    public void Durations_stay_between_100_and_250_ms()
    {
        var tokens = DurationTokens();
        Assert.NotEmpty(tokens);
        var offenders = new List<string>();

        foreach (var source in StyleSources())
        {
            if (Regex.IsMatch(source.Text, @"(?<![\w-])(transition-(property|duration)|animation-duration)\s*:"))
                offenders.Add($"{source.Name}: nur die Kurzschreibweise transition/animation verwenden");

            if (Regex.IsMatch(source.Text, @"(?<![\w])-(webkit|moz|ms|o)-(transition|animation)\s*:"))
                offenders.Add($"{source.Name}: Herstellerpräfix bei transition/animation nicht erlaubt");
        }

        foreach (var item in Items("transition").Concat(Items("animation")))
        {
            if (DurationWaivers.Any(w => w.File == item.File)) continue;

            var (ms, error) = Duration(item, tokens);
            if (error is not null) offenders.Add($"{Describe(item)}: {error}");
            else if (ms is null || (item.Kind == "transition" && item.Tokens[0] == "visibility" && ms == 0)) continue;
            else if (ms < MinMs || ms > MaxMs) offenders.Add($"{Describe(item)}: {ms} ms");
        }

        Assert.Empty(offenders);
    }

    /// <summary>Rules of app.css whose selector touches the classic drawer, comments removed.</summary>
    private static List<(string Selector, string Body)> ClassicDrawerRules()
        => Regex.Matches(StripCssComments(AppCssText()), @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Select(m => (Selector: Regex.Replace(m.Groups["sel"].Value, @"\s+", " ").Trim(), Body: m.Groups["body"].Value))
            .Where(r => r.Selector.Contains("noose-drawer--klassisch", StringComparison.Ordinal)
                        || r.Selector.Contains("noose-nav-klassisch", StringComparison.Ordinal)
                        || r.Selector.Contains("noose-nav-panel", StringComparison.Ordinal))
            .ToList();

    private static IEnumerable<string> TransitionProperties(string body)
        => Regex.Matches(body, @"(?<![\w-])transition\s*:\s*(?<v>[^;]+)")
            .SelectMany(m => Split(Regex.Replace(m.Groups["v"].Value, @"\s+", " ").Trim(), ',').Select(part => Split(part, ' ')[0]));

    [Fact]
    public void Classic_drawer_never_transitions_width()
    {
        var rules = ClassicDrawerRules();
        Assert.NotEmpty(rules);

        var offenders = rules.Where(r => TransitionProperties(r.Body).Any(p => p is "width" or "all"))
            .Select(r => r.Selector).ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Classic_drawer_shadow_is_an_opacity_layer()
    {
        var rules = ClassicDrawerRules();

        Assert.Empty(rules.Where(r => TransitionProperties(r.Body).Contains("box-shadow")).Select(r => r.Selector));

        var layers = rules.Where(r => r.Selector.EndsWith("::after", StringComparison.Ordinal)
                                      && r.Selector.Contains("noose-drawer--klassisch", StringComparison.Ordinal)).ToList();
        Assert.Contains(layers, r => TransitionProperties(r.Body).Contains("opacity"));
        Assert.Contains(layers, r => r.Body.Contains("var(--mud-elevation-8)", StringComparison.Ordinal));
        Assert.DoesNotContain(rules, r => r.Selector.Contains(":hover", StringComparison.Ordinal)
                                          && r.Body.Contains("box-shadow", StringComparison.Ordinal)
                                          && !r.Selector.Contains("::after", StringComparison.Ordinal));
    }

    [Fact]
    public void Motion_section_is_screen_only()
    {
        var css = AppCssText();
        var rawStart = css.IndexOf(MotionMarker, StringComparison.Ordinal);
        var rawEnd = css.IndexOf(MobileMarker, StringComparison.Ordinal);
        Assert.True(rawStart >= 0, $"Abschnitt {MotionMarker} fehlt in app.css");
        Assert.True(rawEnd > rawStart, $"{MotionMarker} muss vor {MobileMarker} stehen");

        var section = StripCssComments(css[(rawStart + MotionMarker.Length)..rawEnd]);
        var offenders = new List<string>();
        var i = 0;
        while (i < section.Length)
        {
            var open = section.IndexOf('{', i);
            if (open < 0)
            {
                if (!string.IsNullOrWhiteSpace(section[i..])) offenders.Add($"Text außerhalb einer Regel: {section[i..].Trim()}");
                break;
            }

            var depth = 0;
            var close = open;
            for (; close < section.Length; close++)
            {
                if (section[close] == '{') depth++;
                else if (section[close] == '}' && --depth == 0) break;
            }

            Assert.True(close < section.Length, "Ungeschlossene Klammer im Bewegungs-Abschnitt");
            var prelude = Regex.Replace(section[i..open], @"\s+", " ").Trim();
            if (prelude != "@media screen") offenders.Add($"Regel ohne @media screen: {prelude}");
            i = close + 1;
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Motion_tokens_and_helper_classes_exist()
    {
        var css = AppCssText();
        var start = css.IndexOf(MotionMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Abschnitt {MotionMarker} fehlt in app.css");
        var section = css[start..css.IndexOf(MobileMarker, StringComparison.Ordinal)];

        Assert.Matches(@"--noose-dauer\s*:\s*150ms", section);
        Assert.Matches(@"--noose-dauer-druck\s*:\s*120ms", section);
        Assert.Matches(@"--noose-kurve\s*:\s*cubic-bezier\(\.2, 0, 0, 1\)", section);
        Assert.Matches(@"\.noose-einblenden\s*\{", section);
        Assert.Matches(@"\.noose-platzhalter\s*\{", section);
        Assert.Matches(@"@keyframes\s+noose-einblenden\s*\{", section);
    }

    [Fact]
    public void No_box_shadow_or_width_transition()
    {
        var offenders = Items("transition")
            .Where(i => i.File.EndsWith(".css", StringComparison.Ordinal) && i.Tokens[0] is "box-shadow" or "width" && !Waived(i, i.Tokens[0]))
            .Select(Describe);

        Assert.Empty(offenders);
    }
}
