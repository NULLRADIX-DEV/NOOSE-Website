using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Dialogs and shared parts are sheets and lines: no card, chip, alert, table or coloured button.</summary>
public sealed class SheetPartsScanTests
{
    // slash means folder
    private static readonly (string Name, string Why)[] Exceptions =
    [
        ("Common/Shared/ImageAttachmentPicker.razor", "citizen and applicant portal"),
        ("Common/Shared/PasteImageButton.razor", "citizen and applicant portal"),
        ("Common/Shared/PrintFrame.razor", "bar of the print pages"),
        ("Common/Shared/RecordSectionRail.razor", "settings and Bewerbungen, not rebuilt yet"),
        ("Common/Shared/StatTile.razor", "page header family, goes with the portals"),
        ("Layout/NavBadgeChip.razor", "old menu, goes with the portals"),
        ("Layout/PublicNav.razor", "public layout"),
        ("Pages/Account/Shared/PushDevicePanel.razor", "also in the portals"),
        ("Pages/Admin/", "settings, not rebuilt yet"),
        ("Pages/Decorations/Shared/CertificatePage.razor", "certificate to print"),
        ("Pages/Portal/", "citizen and applicant portal"),
        ("Pages/Recruiting/Shared/BewerbungMessagePanel.razor", "also in the applicant portal"),
        ("Pages/Recruiting/Shared/BewerbungssperreCard.razor", "also in the applicant portal"),
    ];

    private static readonly Regex OldPart = new(@"<(MudPaper|MudChip|MudAlert|MudTable|MudSimpleTable|MudDataGrid)\b", RegexOptions.Compiled);

    private static readonly Regex Button = new(@"<MudButton\b(?:""[^""]*""|[^>""])*>", RegexOptions.Compiled);

    private static readonly Regex Coloured = new(@"\bColor=""(?!Color\.(?:Default|Inherit)"")", RegexOptions.Compiled);

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));

    /// <summary>Dialogs, shared folders, the common parts and the layouts.</summary>
    private static List<(string Name, string Text)> Parts()
        => Directory.EnumerateFiles(Root(), "*.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(Root(), f).Replace('\\', '/'),
                Text: Regex.Replace(File.ReadAllText(f), @"@\*.*?\*@", string.Empty, RegexOptions.Singleline)))
            .Where(f => f.Name.EndsWith("Dialog.razor", StringComparison.Ordinal)
                || f.Text.Contains("<MudDialog", StringComparison.Ordinal)
                || f.Name.StartsWith("Common/", StringComparison.Ordinal)
                || f.Name.StartsWith("Layout/", StringComparison.Ordinal)
                || f.Name.Contains("/Shared/", StringComparison.Ordinal))
            .ToList();

    private static IEnumerable<string> Hits(string text)
        => OldPart.Matches(text).Select(m => m.Groups[1].Value)
            .Concat(Button.Matches(text).Where(m => Coloured.IsMatch(m.Value)).Select(_ => "coloured MudButton"))
            .Distinct();

    private static bool Covers(string exception, string name)
        => exception.EndsWith('/') ? name.StartsWith(exception, StringComparison.Ordinal) : name == exception;

    [Fact]
    public void No_dialog_or_shared_part_uses_an_old_look()
    {
        var parts = Parts();
        // guards the path
        Assert.True(parts.Count > 100, $"only {parts.Count} parts found");

        Assert.Empty(parts.Where(p => !Exceptions.Any(e => Covers(e.Name, p.Name)))
            .SelectMany(p => Hits(p.Text).Select(hit => $"{p.Name}: {hit}")));
    }

    private static readonly Regex Picker = new(@"<MudAutocomplete\b(?:""[^""]*""|[^>""])*>", RegexOptions.Compiled);

    [Fact]
    public void No_search_picker_submits_its_sheet()
    {
        var pickers = Directory.EnumerateFiles(Root(), "*.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetFileName(f), Text: File.ReadAllText(f)))
            .Where(f => f.Text.Contains("<FormSheet", StringComparison.Ordinal) || f.Name is "PickNames.razor" or "QuickRecordPicker.razor")
            // free text submits
            .SelectMany(f => Picker.Matches(f.Text).Where(m => !m.Value.Contains("CoerceValue=\"true\"", StringComparison.Ordinal))
                .Select(m => (f.Name, Tag: m.Value)))
            .ToList();

        Assert.True(pickers.Count > 20, $"only {pickers.Count} pickers found");
        Assert.Empty(pickers.Where(p => !p.Tag.Contains("form=\"kein\"", StringComparison.Ordinal)).Select(p => p.Name));
    }

    [Fact]
    public void The_menu_settings_fall_back_to_what_is_stored()
    {
        var text = File.ReadAllText(Path.Combine(Root(), "Common", "Navigation", "NavCustomizeDialog.razor"));

        Assert.Contains("@bind:get=\"@(!IsHidden(context))\"", text, StringComparison.Ordinal);
        Assert.Contains("@bind:get=\"@(_prefs.StartRoute ?? \"/dashboard\")\"", text, StringComparison.Ordinal);
        // redraws the row
        Assert.Matches(@"catch \(Exception ex\)\s*\{\s*Snackbar\.Add\(ex\.Message, Severity\.Error\);[^}]*_menuContainer\?\.Refresh\(\);", text);
    }

    [Fact]
    public void Every_exception_is_still_needed()
    {
        var old = Parts().Where(p => Hits(p.Text).Any()).Select(p => p.Name).ToList();

        Assert.All(Exceptions, e => Assert.True(old.Any(name => Covers(e.Name, name)), $"no longer needed: {e.Name} ({e.Why})"));
    }

    [Theory]
    [InlineData("<MudPaper Class=\"pa-2\">", true)]
    [InlineData("<MudChip T=\"string\">x</MudChip>", true)]
    [InlineData("<MudButton OnClick=\"@(() => Save())\" Color=\"Color.Primary\">x</MudButton>", true)]
    [InlineData("<MudButton Color=\"@(_red ? Color.Error : Color.Default)\">x</MudButton>", true)]
    [InlineData("<MudButton Color=\"Color.Inherit\">x</MudButton>", false)]
    [InlineData("<button class=\"knopf\">x</button>", false)]
    public void The_scan_tells_old_from_new(string markup, bool old) => Assert.Equal(old, Hits(markup).Any());
}
