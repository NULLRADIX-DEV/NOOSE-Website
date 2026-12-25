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
        Assert.Contains("ValueChanged=\"@(v => InventoryScanRules.Rename(line, v))\"", Editor);
    }

    [Fact]
    public void ACountWithoutAnItem_StopsTheSaveFirst()
    {
        var method = Method(Editor, "SaveCoreAsync");

        var check = method.IndexOf("InventoryScanRules.RequireNamed(_input.Lines);", StringComparison.Ordinal);
        Assert.True(check >= 0 && check < method.IndexOf("DuplicateCheck.", StringComparison.Ordinal));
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

    [Fact]
    public void RefusedTakeOver_KeepsTheResult()
    {
        var method = Method(Panel, "ApplyAsync");

        var handed = method.IndexOf("await OnApply.InvokeAsync(", StringComparison.Ordinal);
        Assert.True(handed >= 0 && handed < method.IndexOf("Clear();", StringComparison.Ordinal));
        Assert.Contains("private bool MayApply => !Disabled && !_applying", Panel);
    }

    [Fact]
    public void Saving_AsksAboutOpenWork_BeforeAnythingIsBooked()
    {
        var method = Method(Editor, "SaveCoreAsync");

        // going back cancels nothing
        var question = Regex.Match(method, @"if \(_scan is \{ HasOpenWork: true \}\)\s*\{\s*if \(!await ConfirmDialog\.ShowAsync\([\s\S]*?return;\s*\}\s*_scan\.Cancel\(\);");
        Assert.True(question.Success);
        Assert.True(question.Index < method.IndexOf("Evidence.UpdateEntryAsync", StringComparison.Ordinal));
        Assert.True(question.Index < method.IndexOf("Evidence.CreateEntryAsync", StringComparison.Ordinal));
        Assert.Contains("@ref=\"_scan\"", Editor);
    }

    [Fact]
    public void OpenWork_IsPicturesReadsAndResults()
        => Assert.Contains("HasOpenWork => _pictures.Count > 0 || _adding > 0 || _reading is not null || _inventories is not null;", Panel);

    [Fact]
    public void ResultView_KeepsThePicturesOpenable()
    {
        var result = Panel[Panel.IndexOf("@foreach (var image in _readImages)", StringComparison.Ordinal)..];

        Assert.Equal(2, Regex.Count(Panel, @"@foreach \(var picture in _pictures\)"));
        Assert.Contains("EnlargeAsync(image)", result[..result.IndexOf("</div>", StringComparison.Ordinal)]);
    }

    [Fact]
    public void ClearingHint_IsForExistingEntries()
        => Assert.Contains("@if (IsEdit && _input.Lines.Count > LargeEntry)", Editor);

    [Fact]
    public void AnOutdatedDraft_IsKept_UntilTheAgentReloads()
    {
        Assert.Matches(@"@if \(_outdated\)[\s\S]*?OnClick=""ReloadDraftAsync""", Editor);
        Assert.Matches(@"when \(ex\.Message == OperationEvidenceRules\.Changed\)\s*\{\s*_outdated = true;", Method(Editor, "SaveCoreAsync"));

        var method = Method(Editor, "ReloadDraftAsync");
        var question = method.IndexOf("ConfirmDialog.ShowAsync(", StringComparison.Ordinal);
        var discard = method.IndexOf("TextDraft.DiscardScopeAsync(", StringComparison.Ordinal);
        var reset = method.IndexOf("_loadedKey = null;", StringComparison.Ordinal);
        Assert.True(question >= 0 && question < discard && discard < reset
            && reset < method.IndexOf("await OnParametersSetAsync();", StringComparison.Ordinal));
    }

    [Fact]
    public void TheNoteDraft_BelongsToOneProtocolVersion()
    {
        Assert.Contains("DraftKeys.In(DraftScope, NoteField)", Editor);
        Assert.Contains("_input.ProtocolVersion is { } version ? $\"{version}:notiz\" : \"notiz\"", Editor);
    }

    private static string Method(string razor, string name)
        => RazorCode.SplitMembers(razor).Single(m => RazorCode.MemberName(m) == name);

    private static string Source(params string[] parts)
        => File.ReadAllText(Path.GetFullPath(Path.Combine(
            [Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", "Components", .. parts])));

    private static string Here([CallerFilePath] string here = "") => here;
}
