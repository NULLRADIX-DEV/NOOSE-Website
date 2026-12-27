using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>UI motion animates cheap properties for 100 to 250 ms and ignores reduced-motion.</summary>
public sealed class MotionCssScanTests
{
    private const string MotionMarker = "/* === Bewegung === */";
    private const string FluidityMarker = "/* === Fluidity === */";
    private const string MobileMarker = "/* === Handy-Ansicht === */";
    private const double MinMs = 100;
    private const double MaxMs = 250;
    private const double FluidMaxMs = 900;
    private const double ShimmerMaxMs = 1500;

    private static readonly string[] AllowedProperties =
        ["opacity", "transform", "background-color", "color", "border-color", "outline-color", "grid-template-rows"];

    private const string NrSheet = "nr/nullradix.css";
    private const string NrCurve = "cubic-bezier(0.2, 1, 0.3, 1)";

    private static readonly double[] NrDurations = [200, 420, 900];

    // weight and width morphs, the design sheet only
    private static readonly string[] NrProperties = ["font-variation-settings", "font-weight", "width"];

    private static readonly string[] AllowedKeyframeProperties = ["opacity", "transform", "grid-template-rows"];

    private static readonly string[] FluidProperties = ["filter", "clip-path"];

    private static readonly string[] FluidDurationTokens =
        ["dialog", "menue", "gleiten", "eintritt", "druck", "zeile", "badge", "schimmer"];

    private sealed record Source(string Name, string Text);

    private sealed record Item(string File, string Kind, string Declaration, List<string> Tokens, bool Fluid);

    private sealed record Waiver(string File, string Property, string Snippet, string Reason);

    private static readonly Waiver[] PropertyWaivers =
    [
        new("ReconnectModal.razor.css", "display", "display 0.5s allow-discrete", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "overlay", "overlay 0.5s allow-discrete", "Reconnect dialog"),
        new("app.css", "left", "left var(--noose-fluss-gleiten) var(--noose-feder-ruhig)", "MudTabs slider moves by left"),
        new("app.css", "top", "top var(--noose-fluss-gleiten) var(--noose-feder-ruhig)", "MudTabs slider moves by top"),
    ];

    private static readonly Waiver[] DurationWaivers =
    [
        new("ReconnectModal.razor.css", "", "display 0.5s allow-discrete", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "", "overlay 0.5s allow-discrete", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "", "components-reconnect-modal-fadeOutOpacity 0.5s", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "", "components-reconnect-modal-slideUp 1.5s", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "", "components-reconnect-modal-fadeInOpacity 0.5s", "Reconnect dialog"),
        new("ReconnectModal.razor.css", "", "components-rejoining-animation 1.5s", "Reconnect dialog"),
        new("BarChartRace.razor", "", "transform .8s ease", "Chart race"),
        new("TestQuestionnaire.razor", "", "noose-restzeit-puls 1s ease-in-out infinite", "Restzeit pulse"),
    ];

    private static readonly Waiver[] LonghandWaivers =
    [
        new("ReconnectModal.razor.css", "", "animation-delay: -0.5s", "Reconnect dialog"),
    ];

    private static readonly string[] CssWideKeywords = ["inherit", "initial", "unset", "revert", "revert-layer"];

    private static readonly (string File, string Name, string Reason)[] KeyframeWaivers =
    [
        ("ReconnectModal.razor.css", "components-reconnect-modal-slideUp", "Reconnect dialog"),
        ("ReconnectModal.razor.css", "components-reconnect-modal-fadeInOpacity", "Reconnect dialog"),
        ("ReconnectModal.razor.css", "components-reconnect-modal-fadeOutOpacity", "Reconnect dialog"),
        ("ReconnectModal.razor.css", "components-rejoining-animation", "Reconnect dialog"),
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

    /// <summary>Fluidity section bounds in the comment-stripped text of app.css.</summary>
    private static readonly Lazy<(int Start, int End)> FluidityBounds = new(FluidityRange);

    private static (int Start, int End) FluidityRange()
    {
        var css = AppCssText();
        var start = css.IndexOf(FluidityMarker, StringComparison.Ordinal);
        var end = css.IndexOf(MobileMarker, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "Fluidity-Abschnitt fehlt oder steht falsch in app.css");
        return (StripCssComments(css[..start]).Length, StripCssComments(css[..end]).Length);
    }

    private static bool InFluiditySection(Source source, int index)
        => source.Name == "app.css" && FluidityBounds.Value is var (start, end) && index >= start && index < end;

    private static string NrCssText() => File.ReadAllText(Path.Combine(ProjectDir(), "wwwroot", "nr", "nullradix.css"));

    /// <summary>app.css, the design sheet, every scoped stylesheet and every component, comments removed.</summary>
    private static List<Source> StyleSources()
    {
        var files = Files("*.razor.css").Concat(Files("*.razor")).Append(Path.Combine(ProjectDir(), "wwwroot", "app.css"));
        return files.Select(p => new Source(Path.GetFileName(p), StripComments(p, File.ReadAllText(p)).Replace("@@", "@")))
            .Append(new Source(NrSheet, StripCssComments(NrCssText())))
            .ToList();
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
            foreach (Match m in Regex.Matches(source.Text, $@"(?<![\w-]){kind}\s*:\s*(?<v>[^;{{}}""']+)"))
            {
                var declaration = Regex.Replace(m.Groups["v"].Value, @"\s+", " ").Trim();
                if (declaration == "none") continue;
                var end = m.Index + m.Length;
                if (source.Name.EndsWith(".razor", StringComparison.Ordinal) && end < source.Text.Length && source.Text[end] == '{')
                    declaration += " @{";
                var fluid = InFluiditySection(source, m.Index);
                items.AddRange(Split(declaration, ',').Select(part => new Item(source.Name, kind, declaration, Split(part, ' '), fluid)));
            }
        }

        return items;
    }

    /// <summary>Duration tokens from app.css and the design sheet, larger level wins.</summary>
    private static Dictionary<string, double> DurationTokens()
        => Regex.Matches(AppCssText() + NrCssText(), @"(--noose-(?:dauer|fluss)[\w-]*|--(?:fast|dur|slow)(?![\w-]))\s*:\s*([\d.]+)ms")
            .GroupBy(m => m.Groups[1].Value)
            .ToDictionary(g => g.Key, g => g.Max(m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>Every time value of one transition or animation part in ms, in order; tokens resolve via :root.</summary>
    private static (List<double> Times, string? Error) Times(Item item, Dictionary<string, double> tokens)
    {
        var times = new List<double>();
        foreach (var token in item.Tokens)
        {
            if (token.Contains('@', StringComparison.Ordinal)) return (times, $"interpolierte Dauer {token}");

            var time = Regex.Match(token, @"^(?<n>\d*\.?\d+)(?<u>ms|s)$");
            if (time.Success)
            {
                times.Add(double.Parse(time.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture)
                          * (time.Groups["u"].Value == "s" ? 1000 : 1));
            }
            else if (token.StartsWith("var(", StringComparison.Ordinal))
            {
                var name = Regex.Match(token, @"^var\((--[\w-]+)\)$").Groups[1].Value;
                if (item.File == NrSheet && name == "--ease") continue;
                if (name == "--noose-kurve" || item.Fluid && name is "--noose-feder" or "--noose-feder-ruhig") continue;
                if (!tokens.TryGetValue(name, out var resolved)) return (times, $"unbekannte Variable {token}");
                times.Add(resolved);
            }
            else if (token.StartsWith("calc(", StringComparison.Ordinal))
            {
                return (times, $"nicht prüfbare Zeit {token}");
            }
        }

        return (times, null);
    }

    private static bool InRange(double ms, bool fluid = false, bool shimmer = false)
        => ms >= MinMs && ms <= (fluid ? shimmer ? ShimmerMaxMs : FluidMaxMs : MaxMs);

    private static bool UsesShimmer(Item item) => item.Tokens.Contains("var(--noose-fluss-schimmer)");

    /// <summary>The visibility step is 0s, then a --noose-dauer token as delay, per R1.</summary>
    private static bool IsVisibilityStep(Item item, List<double> times)
        => item.Kind == "transition" && item.Tokens[0] == "visibility" && times.Count == 2 && times[0] == 0 && InRange(times[1])
           && item.Tokens.Count(t => t.StartsWith("var(--noose-dauer", StringComparison.Ordinal)) == 1;

    private static bool NoTimeAllowed(Item item)
        => item.Tokens.Count == 1 && (item.Tokens[0] == "none" || CssWideKeywords.Contains(item.Tokens[0]));

    /// <summary>The first problem of a part's time values, or null.</summary>
    private static string? TimeProblem(Item item, Dictionary<string, double> tokens)
    {
        var (times, error) = Times(item, tokens);
        if (error is not null) return error;
        if (item.File == NrSheet) return NrProblem(item, times);
        if (IsVisibilityStep(item, times)) return null;
        if (times.Count == 0)
            return item.File.EndsWith(".razor", StringComparison.Ordinal) && !NoTimeAllowed(item) ? "keine Zeitangabe" : null;
        if (times.Count > 1) return $"Verzögerung nicht erlaubt ({string.Join(", ", times)} ms)";
        return InRange(times[0], item.Fluid, UsesShimmer(item)) ? null : $"{times[0]} ms";
    }

    /// <summary>The design sheet moves with its own three steps and one curve.</summary>
    private static string? NrProblem(Item item, List<double> times)
    {
        if (item.Tokens[0] == "none") return null;
        if (times.Count != 1 || !NrDurations.Contains(times[0])) return $"Dauer nicht 200, 420 oder 900 ms ({string.Join(", ", times)})";
        return item.Tokens.Contains("var(--ease)") ? null : "andere Kurve";
    }

    private static bool Waived(Item item, string property)
        => PropertyWaivers.Any(w => w.File == item.File && w.Property == property && Part(item).Contains(w.Snippet, StringComparison.Ordinal));

    private static string Part(Item item) => string.Join(" ", item.Tokens);

    private static bool DurationWaived(Item item)
        => DurationWaivers.Any(w => w.File == item.File && Part(item).Contains(w.Snippet, StringComparison.Ordinal));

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

    private const string MarkupPattern = @"</[A-Za-z]|^\s*@(code|page|inject)\b";

    [Fact]
    public void Razor_comment_stripping_never_removes_markup()
    {
        var offenders = Files("*.razor")
            .SelectMany(p =>
            {
                var raw = File.ReadAllText(p);
                var rest = StripComments(p, raw);
                return Regex.Matches(raw, MarkupPattern, RegexOptions.Multiline)
                    .Select(m => m.Value.Trim())
                    .GroupBy(v => v)
                    .Where(g => Regex.Matches(rest, MarkupPattern, RegexOptions.Multiline).Count(m => m.Value.Trim() == g.Key) < g.Count())
                    .Select(g => $"{Path.GetFileName(p)}: {g.Key}");
            })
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
            if (AllowedProperties.Contains(property) || item.Fluid && FluidProperties.Contains(property)) continue;
            if (item.File == NrSheet && (property == "none" || NrProperties.Contains(property))) continue;
            if (property == "visibility" && Times(item, tokens) is { Error: null } t && IsVisibilityStep(item, t.Times)) continue;
            if (!Waived(item, property)) offenders.Add($"{Describe(item)} animiert {property}");
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Design_sheet_keeps_its_curve_and_widens_only_the_clock()
    {
        var css = StripCssComments(NrCssText());
        Assert.Contains($"--ease: {NrCurve};", css);

        var offenders = Regex.Matches(css, @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Where(m => TransitionProperties(m.Groups["body"].Value).Contains("width"))
            .Select(m => m.Groups["sel"].Value.Trim())
            .Where(selector => !selector.EndsWith("#uhr", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(offenders);
    }

    /// <summary>Every @keyframes block: name, body and Fluidity flag.</summary>
    private static List<(string File, string Name, string Body, bool Fluid)> KeyframeBlocks()
    {
        var blocks = new List<(string, string, string, bool)>();
        foreach (var source in StyleSources())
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

                blocks.Add((source.Name, m.Groups["name"].Value, source.Text[(m.Index + m.Length)..end], InFluiditySection(source, m.Index)));
            }
        }

        return blocks;
    }

    [Fact]
    public void Keyframes_only_animate_opacity_and_transform_and_grid_rows()
    {
        var offenders = new List<string>();

        foreach (var (file, name, body, fluid) in KeyframeBlocks())
        {
            if (KeyframeWaivers.Any(w => w.File == file && w.Name == name)) continue;

            foreach (Match property in Regex.Matches(body, @"(?<![\w-])([a-z][a-z-]*)\s*:"))
            {
                var allowed = AllowedKeyframeProperties.Contains(property.Groups[1].Value)
                              || fluid && FluidProperties.Contains(property.Groups[1].Value);
                if (!allowed) offenders.Add($"{file}: @keyframes {name} animiert {property.Groups[1].Value}");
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
            foreach (Match m in Regex.Matches(source.Text, @"(?<![\w-])((transition-(property|duration|delay|timing-function)|animation-(duration|delay))\s*:\s*(?<v>[^;{}]*))"))
            {
                var text = Regex.Replace(m.Value, @"\s+", " ").Trim();
                var resetDelay = Regex.IsMatch(text, @"^transition-delay\s*:\s*0s$");
                if (resetDelay || LonghandWaivers.Any(w => w.File == source.Name && text == w.Snippet)) continue;
                offenders.Add($"{source.Name}: nur die Kurzschreibweise transition/animation verwenden: {text}");
            }

            if (Regex.IsMatch(source.Text, @"(?<![\w])-(webkit|moz|ms|o)-(transition|animation)(-[a-z-]+)?\s*:"))
                offenders.Add($"{source.Name}: Herstellerpräfix bei transition/animation nicht erlaubt");

            if (source.Name.EndsWith(".razor", StringComparison.Ordinal)
                && Regex.IsMatch(source.Text, @"(?<![\w-])(transition|animation)\s*:\s*(?=[""'{]|$)", RegexOptions.Multiline))
                offenders.Add($"{source.Name}: transition/animation ohne Zeitangabe im Quelltext");
        }

        foreach (var item in Items("transition").Concat(Items("animation")))
        {
            if (DurationWaived(item)) continue;

            var problem = TimeProblem(item, tokens);
            if (problem is not null) offenders.Add($"{Describe(item)}: {problem}");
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
    public void Classic_drawer_slide_rules_sit_in_the_desktop_pointer_query()
    {
        const string query = "@media screen and (min-width: 960px) and (hover: hover) and (pointer: fine) {";
        var css = StripCssComments(AppCssText());
        var start = css.IndexOf(query, StringComparison.Ordinal);
        Assert.True(start >= 0, "Media-Query der Klassik-Leiste fehlt");

        var open = start + query.Length - 1;
        var depth = 0;
        var close = open;
        for (; close < css.Length; close++)
        {
            if (css[close] == '{') depth++;
            else if (css[close] == '}' && --depth == 0) break;
        }

        var inside = css[open..close];
        var outside = css[..start] + css[(close + 1)..];
        Assert.Contains("translateX(-236px)", inside, StringComparison.Ordinal);
        Assert.Contains("margin-left: 64px", inside, StringComparison.Ordinal);
        Assert.Contains("width: 64px", inside, StringComparison.Ordinal);
        Assert.Contains(":hover .noose-nav-panel", inside, StringComparison.Ordinal);

        var strays = Regex.Matches(outside, @"(?<sel>[^{}]+)\{(?<body>[^{}]*)\}")
            .Where(m => m.Groups["sel"].Value.Contains("noose-drawer--klassisch", StringComparison.Ordinal)
                        && Regex.IsMatch(m.Groups["body"].Value, @"translateX|visibility|width:\s*64px|margin-left:\s*64px"))
            .Select(m => m.Groups["sel"].Value.Trim()).ToList();
        Assert.Empty(strays);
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
            // the clock only, pinned by its own test
            .Where(i => i.File != NrSheet || i.Tokens[0] != "width")
            .Select(Describe);

        Assert.Empty(offenders);
    }

    [Fact]
    public void No_razor_still_animates_width()
    {
        var offenders = Files("*.razor")
            .Where(p => Regex.IsMatch(StripRazorComments(File.ReadAllText(p)), @"transition\s*:\s*width\b"))
            .Select(Path.GetFileName);

        Assert.Empty(offenders);
    }

    private static string Block(string section, string selector)
    {
        var m = Regex.Match(section, Regex.Escape(selector) + @"\s*\{(?<body>[^{}]*)\}");
        Assert.True(m.Success, $"{selector} fehlt im Fluidity-Abschnitt");
        return m.Groups["body"].Value;
    }

    private static string FluiditySection()
    {
        var css = AppCssText();
        var start = css.IndexOf(FluidityMarker, StringComparison.Ordinal);
        var end = css.IndexOf(MobileMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Abschnitt {FluidityMarker} fehlt in app.css");
        Assert.True(end > start, $"{FluidityMarker} muss vor {MobileMarker} stehen");
        return css[start..end];
    }

    [Fact]
    public void Fluidity_section_exists_after_motion_section()
    {
        var css = AppCssText();
        var motion = css.IndexOf(MotionMarker, StringComparison.Ordinal);
        var fluidity = css.IndexOf(FluidityMarker, StringComparison.Ordinal);
        var mobile = css.IndexOf(MobileMarker, StringComparison.Ordinal);
        Assert.True(motion >= 0 && fluidity > motion, $"{FluidityMarker} muss nach {MotionMarker} stehen");
        Assert.True(mobile > fluidity, $"{FluidityMarker} muss vor {MobileMarker} stehen");

        var section = StripCssComments(css[(fluidity + FluidityMarker.Length)..mobile]);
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

            Assert.True(close < section.Length, "Ungeschlossene Klammer im Fluidity-Abschnitt");
            var prelude = Regex.Replace(section[i..open], @"\s+", " ").Trim();
            if (prelude != "@media screen") offenders.Add($"Regel ohne @media screen: {prelude}");
            i = close + 1;
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Fluidity_tokens_cover_both_levels()
    {
        var section = StripCssComments(FluiditySection());
        var krass = Block(section, ":root");
        var mittel = Block(section, "[data-fluid=mittel]");
        var offenders = new List<string>();

        foreach (var name in FluidDurationTokens)
        {
            var token = $"--noose-fluss-{name}";
            foreach (var (level, body) in new[] { ("Krass", krass), ("Mittel", mittel) })
            {
                var m = Regex.Match(body, Regex.Escape(token) + @"\s*:\s*(?<n>[\d.]+)ms");
                if (!m.Success)
                {
                    offenders.Add($"{token} fehlt bei {level}");
                    continue;
                }

                var ms = double.Parse(m.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (!InRange(ms, true, name == "schimmer")) offenders.Add($"{token} ({level}) hat {ms} ms");
            }
        }

        foreach (var (level, body) in new[] { ("Krass", krass), ("Mittel", mittel) })
            if (!Regex.IsMatch(body, @"--noose-feder\s*:\s*linear\(")) offenders.Add($"--noose-feder fehlt bei {level}");

        if (!Regex.IsMatch(krass, @"--noose-feder-ruhig\s*:\s*linear\(")) offenders.Add("--noose-feder-ruhig fehlt bei Krass");

        Assert.Empty(offenders);
    }

    [Fact]
    public void Spring_tokens_resolve_only_in_the_fluidity_section()
    {
        var tokens = DurationTokens();
        List<string> parts = ["transform", "var(--noose-fluss-gleiten)", "var(--noose-feder)"];

        Assert.Null(TimeProblem(new Item("app.css", "transition", "x", parts, true), tokens));
        Assert.Contains("unbekannte Variable", TimeProblem(new Item("app.css", "transition", "x", parts, false), tokens));
    }

    [Fact]
    public void Fluidity_exceptions_stay_inside_their_section()
    {
        var offenders = new List<string>();

        foreach (var item in Items("transition").Where(i => !i.Fluid))
            if (item.Tokens.Any(t => FluidProperties.Contains(t))) offenders.Add($"{Describe(item)} animiert filter oder clip-path");

        foreach (var (file, name, body, fluid) in KeyframeBlocks().Where(b => !b.Fluid))
            if (Regex.IsMatch(body, @"(?<![\w-])(filter|clip-path)\s*:")) offenders.Add($"{file}: @keyframes {name} animiert filter oder clip-path");

        foreach (var source in StyleSources())
        {
            foreach (Match m in Regex.Matches(source.Text, "::view-transition"))
                if (!InFluiditySection(source, m.Index)) offenders.Add($"{source.Name}: ::view-transition außerhalb des Fluidity-Abschnitts");
        }

        Assert.Empty(offenders.Distinct());
    }
}
