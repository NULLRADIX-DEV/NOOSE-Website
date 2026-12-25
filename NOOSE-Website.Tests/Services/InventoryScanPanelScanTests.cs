using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Wiring of the screenshot panel that no unit test can click.</summary>
public sealed class InventoryScanPanelScanTests
{
    private static readonly string Panel = Source("Common", "Shared", "InventoryScanPanel.razor");
    private static readonly string Editor = Source("Pages", "Evidence", "EvidenceEntryEditor.razor");

    [Fact]
    public void Saving_LocksThePanelAndTheLinePicker()
    {
        Assert.Contains("Disabled=\"_saving\"", Assert.Single(Regex.Matches(Editor, @"<InventoryScanPanel\s[\s\S]*?/>")).Value);

        // component and button
        var picker = Assert.Single(Regex.Matches(Editor, @"<MudFileUpload\s[\s\S]*?</MudFileUpload>")).Value;
        Assert.Equal(2, Regex.Count(picker, "Disabled=\"_saving\""));
        Assert.Matches(@"if \(_saving\)\s*\{\s*return;", Method(Editor, "OnLineImageChanged"));
    }

    [Fact]
    public void Panel_StandsAboveTheLines()
        => Assert.True(Editor.IndexOf("<InventoryScanPanel ", StringComparison.Ordinal)
            < Editor.IndexOf("@foreach (var line in _input.Lines)", StringComparison.Ordinal));

    [Fact]
    public void ReplacedLines_LoseTheirPictures()
    {
        var method = Method(Editor, "ApplyScan");

        Assert.Contains("_input.Lines = InventoryScanRules.Merge(_input.Lines, items, scan.Replace);", method);
        Assert.Contains("_lineImages.Remove(gone);", method);
    }

    [Fact]
    public void RenamedLine_LetsGoOfItsItem()
    {
        Assert.Contains("ValueChanged=\"@(v => Rename(line, v))\"", Editor);
        Assert.Contains("line.ItemId = null;", Method(Editor, "Rename"));
    }

    [Fact]
    public void ListShowsWhatWasRead_AndWhatIsNew()
    {
        Assert.Contains("gelesen als @item.ReadAs", Panel);
        Assert.Matches(@"@if \(item\.ItemId is null\)\s*\{\s*<MudChip [^>]*>neu im Katalog</MudChip>", Panel);
    }

    [Fact]
    public void CheckMark_NeedsAVerifiedSum()
    {
        Assert.Matches(@"@if \(inventory\.Verified\)\s*\{\s*<MudIcon Icon=""@Icons\.Material\.Filled\.CheckCircle""", Panel);
        Assert.Single(Regex.Matches(Panel, "CheckCircle"));
        Assert.Contains("@foreach (var warning in inventory.Warnings)", Panel);
    }

    [Fact]
    public void SecondClick_StartsNoSecondRead()
    {
        var method = Method(Panel, "ReadAsync");

        var guard = method.IndexOf("if (!MayRead)", StringComparison.Ordinal);
        var mark = method.IndexOf("_reading = reading;", StringComparison.Ordinal);
        Assert.True(guard >= 0 && guard < mark && mark < method.IndexOf("await ", StringComparison.Ordinal));
        Assert.Contains("private bool Busy => Disabled || _reading is not null;", Panel);
        Assert.Contains("private bool Locked => Busy || _state is not { Available: true };", Panel);
        Assert.Contains("private bool MayRead => !Locked && _inventories is null && _adding == 0", Panel);
    }

    [Fact]
    public void LeavingThePage_CancelsTheRead()
    {
        Assert.Contains("public void Dispose() => _closed.Cancel();", Panel);
        Assert.Contains("CreateLinkedTokenSource(_closed.Token)", Method(Panel, "ReadAsync"));
    }

    [Fact]
    public void FailedRead_KeepsThePictures()
    {
        Assert.DoesNotContain("_pictures.Clear", Method(Panel, "ReadAsync"));
        Assert.DoesNotContain("Clear();", Method(Panel, "ReadAsync"));
        Assert.Contains("_pictures.Clear();", Method(Panel, "Clear"));
    }

    private static string Method(string razor, string name)
        => RazorCode.SplitMembers(razor).Single(m => RazorCode.MemberName(m) == name);

    private static string Source(params string[] parts)
        => File.ReadAllText(Path.GetFullPath(Path.Combine(
            [Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", "Components", .. parts])));

    private static string Here([CallerFilePath] string here = "") => here;
}
