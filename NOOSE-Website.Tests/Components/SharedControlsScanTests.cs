using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Every choice, number, date and menu comes from the shared controls.</summary>
public sealed class SharedControlsScanTests
{
    // still MudBlazor's own field; the list only gets shorter
    private static readonly string[] MudNumbers =
    [
        "Components/Common/Shared/PublicTemplateDialog.razor", "Components/Common/Shared/WarnhinweisDialog.razor",
        "Components/Pages/Admin/", "Components/Pages/Handbook/Shared/", "Components/Pages/Laws/Shared/",
    ];

    // moves over with the rebuild of the analysis pages
    private static readonly string[] PlainNumbers = ["Components/Analysis/Nr/RuleSheet.razor"];

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static readonly Lazy<IReadOnlyList<(string Name, string Text)>> Pages = new(() =>
        Directory.GetFiles(Path.Combine(Project(), "Components"), "*.razor", SearchOption.AllDirectories)
            .Select(path => (Path.GetRelativePath(Project(), path).Replace('\\', '/'),
                Regex.Replace(File.ReadAllText(path), @"@\*.*?\*@", "", RegexOptions.Singleline)))
            .ToList());

    private static string Asset(string name) => File.ReadAllText(Path.Combine(Project(), "wwwroot", "nr", name));

    private static List<string> With(string pattern, params string[] allowed)
        => Pages.Value.Where(p => Regex.IsMatch(p.Text, pattern) && !allowed.Any(a => p.Name.StartsWith(a, StringComparison.Ordinal)))
            .Select(p => p.Name).ToList();

    [Fact]
    public void Numbers_use_the_shared_field()
    {
        Assert.True(Pages.Value.Count > 400, $"nur {Pages.Value.Count} Dateien gelesen");
        Assert.Empty(With(@"type=""number""", PlainNumbers));
        Assert.Empty(With(@"<MudNumericField\b", MudNumbers));
    }

    [Fact]
    public void Sliders_carry_the_class_the_script_looks_for()
        => Assert.Empty(Pages.Value.SelectMany(p => Regex.Matches(p.Text, @"<input\b[^>]*type=""range""").Select(m => (p.Name, m.Value)))
            .Where(m => !m.Value.Contains("class=\"regler\"", StringComparison.Ordinal)).Select(m => m.Name));

    [Fact]
    public void Choices_carry_the_class_that_styles_their_list()
        => Assert.Empty(Pages.Value.SelectMany(p => Regex.Matches(p.Text, @"<select\b[^>]*").Select(m => (p.Name, m.Value)))
            .Where(m => !Regex.IsMatch(m.Value, @"class=""feld[ ""]")).Select(m => m.Name));

    [Fact]
    public void Days_use_the_shared_calendar() => Assert.Empty(With(@"type=""(date|datetime-local)""|""datetime-local"""));

    [Fact]
    public void Every_menu_is_the_shared_one()
        => Assert.Equal(["Components/Common/Nr/MoreMenu.razor"], With(@"<details\b[^>]*class=""menu\b"));

    [Fact]
    public void What_deletes_stands_last_and_apart()
    {
        // one entry alone needs no line
        var offenders = Pages.Value
            .SelectMany(p => Regex.Matches(p.Text, @"<MoreMenu\b.*?</MoreMenu>", RegexOptions.Singleline).Select(m => (p.Name, m.Value)))
            .Where(m => !m.Name.StartsWith("Components/Analysis/", StringComparison.Ordinal))
            .Where(m => Regex.Matches(m.Value, @"<(button|a)\b").Count > 1)
            .Where(m => Regex.IsMatch(m.Value, @">\s*Löschen\s*</button>"))
            .Where(m => !Regex.IsMatch(m.Value, @"(<hr />|Apart=""true"">)(?:(?!<hr />|<MenuGroup).)*>\s*Löschen\s*</button>\s*(?:\}|</AuthorizeView>|</MenuGroup>|\s)*</MoreMenu>",
                RegexOptions.Singleline))
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_controls_come_with_every_page()
    {
        var app = Pages.Value.Single(p => p.Name == "Components/App.razor").Text;

        Assert.Contains("@Assets[\"nr/bedienung.js\"]", app, StringComparison.Ordinal);
    }

    [Fact]
    public void No_name_on_the_stage_gets_a_box_back()
    {
        var css = Regex.Replace(Asset("nullradix.css"), @"/\*.*?\*/", "", RegexOptions.Singleline);
        // the hint under the pointer is the only one with a ground of its own
        var painted = Regex.Matches(css, @"(?<sel>[^{}]*\.lab\b[^{}]*)\{(?<body>[^{}]*)\}")
            .Where(m => Regex.IsMatch(m.Groups["body"].Value, @"background: (?!none)"))
            .Select(m => m.Groups["sel"].Value.Trim())
            .Where(s => !s.Contains(".tipp", StringComparison.Ordinal))
            .ToList();
        var cleared = Regex.Match(css, @"(?<sel>[^{}]*\.lab\.wort[^{}]*)\{ background: none; \}").Groups["sel"].Value;

        // each rule of the template is taken back further down
        Assert.All(painted.SelectMany(s => s.Split(',')).Select(s => s.Trim()), s =>
            Assert.True(cleared.Contains(s, StringComparison.Ordinal) || s == ":where(.nr) .lab.aktiv", s));
        Assert.Contains("swarm.frei(", Asset("buehne.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void Names_in_the_side_list_stay_short()
    {
        var folder = Path.Combine(Project(), "Models", "Lists");
        var long_ = Directory.GetFiles(folder, "*Presets.cs")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"new\((?:""[^""]*""|\w+), ""(?<label>[^""]+)""").Select(m => m.Groups["label"].Value))
            .Where(l => l.Length > 26)
            .ToList();

        Assert.Empty(long_);
    }
}
