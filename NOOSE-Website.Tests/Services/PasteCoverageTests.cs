using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Pasted pictures respect the page state.</summary>
public sealed class PasteCoverageTests
{
    /// <summary>Pickers for ZIP, XLSX and PDF.</summary>
    private static readonly string[] NoPictures =
        ["DocumentEditor.razor", "GoogleImportDialog.razor", "InvestigationImport.razor", "SlidesImportDialog.razor"];

    [Fact]
    public void EveryImageUpload_OffersPaste()
    {
        var pickers = RazorFiles()
            .Where(f => f.Text.Contains("<MudFileUpload", StringComparison.Ordinal) || f.Text.Contains("<InputFile", StringComparison.Ordinal))
            .ToList();

        Assert.All(NoPictures, name => Assert.Contains(pickers, f => f.Name == name));
        var offenders = pickers
            .Where(f => !NoPictures.Contains(f.Name) && !f.Text.Contains("<PasteImageButton ", StringComparison.Ordinal))
            .Select(f => f.Name);
        Assert.Empty(offenders);
    }

    [Fact]
    public void EveryPasteSpot_HasAZone()
    {
        var spots = RazorFiles().Where(f => f.Text.Contains("<PasteImageButton ", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(spots);
        Assert.Empty(spots.Where(f => !f.Text.Contains("data-einfuegen-zone", StringComparison.Ordinal)).Select(f => f.Name));
    }

    [Theory]
    [InlineData("PublicLeadershipPanel.razor", "@foreach (var row in _rows)", "row.AgentId")]
    [InlineData("DrugRouteStationsPanel.razor", "@foreach (var s in _stations)", "s.Id")]
    [InlineData("EvidenceEntryEditor.razor", "@foreach (var line in _input.Lines)", "line")]
    public void EveryRow_HasItsOwnZone(string file, string loop, string key)
    {
        var text = RazorFiles().Single(f => f.Name == file).Text;

        var row = text.IndexOf(loop, StringComparison.Ordinal);
        var zone = text.IndexOf("data-einfuegen-zone", StringComparison.Ordinal);
        var button = text.IndexOf("<PasteImageButton ", StringComparison.Ordinal);
        Assert.True(row >= 0 && row < zone && zone < button);

        // zone follows row
        var tag = Regex.Match(text[row..], @"<\w+\s[^<>]*data-einfuegen-zone[^<>]*>").Value;
        Assert.Contains($"@key=\"{key}\"", tag);
    }

    [Theory]
    [InlineData("OnPhotoPastedAsync", "OnPasted.InvokeAsync")]
    [InlineData("OnPhotoTooLarge", "Snackbar.Add")]
    public void Disabled_StopsAPaste(string name, string effect)
    {
        var method = RazorMethod("PasteImageButton.razor", name);

        var guard = Regex.Match(method, @"if \(_disposed \|\| Disabled\)\s*\{\s*return;");
        Assert.True(guard.Success);
        Assert.True(guard.Index < method.IndexOf(effect, StringComparison.Ordinal));
    }

    [Fact]
    public void OpenDialog_BlocksThePageBehind()
    {
        var method = JsFunction("fotoeinfuegen.js", "waehle");

        // last one wins
        Assert.Matches(@"const (\w+) = document\.querySelectorAll\('\.mud-dialog-container'\);\s*const dialog = \1\[\1\.length - 1\];", method);
        Assert.Contains("dialog.contains(z.anker)", method);
    }

    [Fact]
    public void ClickedZone_NeverFillsAnother()
    {
        var pick = JsFunction("fotoeinfuegen.js", "waehle");
        var click = JsFunction("fotoeinfuegen.js", "beimKlick");

        Assert.Contains("closest?.('[data-einfuegen-zone]')", click);
        Assert.Contains("return offen.find(z => z.anker.closest('[data-einfuegen-zone]') === zuletzt) ?? null;", pick);
    }

    [Theory]
    [InlineData("MyProfil.razor")]
    [InlineData("SystemSettingsPanel.razor")]
    [InlineData("PublicLeadershipPanel.razor")]
    [InlineData("DrugRouteStationsPanel.razor")]
    [InlineData("PresentationEditor.razor")]
    [InlineData("EvidenceEntryEditor.razor")]
    public void ReplacingSpot_NeedsAClick(string file)
    {
        var text = RazorFiles().Single(f => f.Name == file).Text;

        var button = Assert.Single(Regex.Matches(text, @"<PasteImageButton\s[\s\S]*?/>"));
        Assert.Contains("NeedsClick=\"true\"", button.Value);
    }

    [Fact]
    public void Fallback_SkipsSpotsThatNeedAClick()
    {
        var pick = JsFunction("fotoeinfuegen.js", "waehle");
        var button = RazorMethod("PasteImageButton.razor", "OnAfterRenderAsync");

        Assert.Contains("const frei = offen.filter(z => !z.nurNachKlick);", pick);
        Assert.Contains("return frei[0] ?? null;", pick);
        Assert.Contains("Limit(MaxBytes), NeedsClick)", button);
        Assert.Contains("const ziel = { anker, ref, maxBytes, nurNachKlick };", JsFunction("fotoeinfuegen.js", "attach"));
    }

    [Fact]
    public void Pictures_AreSentOneByOne()
    {
        var method = JsFunction("fotoeinfuegen.js", "sende");

        Assert.Contains("await ref.invokeMethodAsync('OnPhotoPastedAsync'", method);
    }

    private static List<(string Name, string Text)> RazorFiles()
        => Directory.GetFiles(AppPath("Components"), "*.razor", SearchOption.AllDirectories)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();

    private static string RazorMethod(string file, string name)
    {
        var path = Directory.GetFiles(AppPath("Components"), file, SearchOption.AllDirectories).Single();
        return RazorCode.SplitMembers(File.ReadAllText(path)).Single(m => RazorCode.MemberName(m) == name);
    }

    private static string JsFunction(string file, string name)
    {
        var text = File.ReadAllText(AppPath("wwwroot", "js", file));
        var start = text.IndexOf($"function {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{name} missing in {file}");

        var depth = 0;
        for (var i = text.IndexOf('{', start); i < text.Length; i++)
        {
            depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
            if (depth == 0)
            {
                return text[start..(i + 1)];
            }
        }
        return text[start..];
    }

    private static string AppPath(params string[] parts)
        => Path.GetFullPath(Path.Combine([Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", .. parts]));

    private static string Here([CallerFilePath] string here = "") => here;
}
