using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Tests.Services;

/// <summary>Wiring of the evidence protocols on the operation that no unit test can click.</summary>
public sealed class OperationEvidenceScanTests
{
    private static readonly string Detail = Source("OperationDetail.razor");
    private static readonly string Print = Source("OperationPrint.razor");
    private static readonly string Panel = Source("..", "..", "Operations", "Nr", "OperationEvidenceSection.razor");
    private static readonly string Dialog = Source("Shared", "OperationEvidenceDialog.razor");

    [Fact]
    public void TheSection_IsInternalOnly()
    {
        var partner = OperationSections.For(new OperationSectionContext("op", "Zugriff", IsPartner: true));
        Assert.DoesNotContain(partner, l => l.Slug == OperationSections.Protocols);
        // a partner's page never asks for protocols
        Assert.Matches(@"if \(_isPartner\)\s*\{\s*return parts;\s*\}[\s\S]*Evidence\.GetAsync", Detail);
        Assert.Single(Regex.Matches(Detail, @"Evidence\.GetAsync"));
    }

    [Fact]
    public void Print_LoadsProtocolsOnlyInsideTheInternalBranch()
    {
        var branch = Regex.Match(Print, @"if \(!_isPartner\)\s*\{(?<body>[\s\S]*?)\n            \}");

        Assert.Contains("OperationEvidence.GetAsync(Id, scope, user)", branch.Groups["body"].Value);
        Assert.Single(Regex.Matches(Print, @"OperationEvidence\.GetAsync"));
        Assert.Contains("@(HasEvidence ? \"3\" : \"2\") | Abschlussvermerk", Print);
        Assert.DoesNotContain(".Photos", Print);
    }

    [Fact]
    public void TheDialog_HasOnePasteTarget()
    {
        Assert.Single(Regex.Matches(Dialog, "data-einfuegen-zone"));
        Assert.Single(Regex.Matches(Dialog, @"<PasteImageButton\s"));
        // scan collects nothing
        var scan = Assert.Single(Regex.Matches(Dialog, @"<InventoryScanPanel\s[\s\S]*?/>")).Value;
        Assert.Contains("Images=\"@ScanImages()\"", scan);
        Assert.Contains("SingleInventory=\"true\"", scan);
        Assert.Contains("Disabled=\"_busy\"", scan);
    }

    [Fact]
    public void Closing_AsksFirst()
    {
        Assert.Contains("BackdropClick = false", Dialog);
        Assert.Contains("CloseOnEscapeKey = false", Dialog);
        Assert.Contains("await MayLeaveAsync()", Method(Dialog, "CloseAsync"));
        Assert.Contains("await MayLeaveAsync()", Method(Dialog, "BeforeLeaveAsync"));
        Assert.Contains("HasOpenWork: true", Method(Dialog, "MayLeaveAsync"));
        Assert.Contains("HasChanges: true", Method(Dialog, "MayLeaveAsync"));
    }

    [Fact]
    public void Saving_BlocksASecondClick_AndAsksAboutAnOpenScanFirst()
    {
        var method = Method(Dialog, "SaveAsync");

        var guard = method.IndexOf("if (_busy ", StringComparison.Ordinal);
        var mark = method.IndexOf("_busy = true;", StringComparison.Ordinal);
        Assert.True(guard >= 0 && guard < mark && mark < method.IndexOf("await ", StringComparison.Ordinal));
        Assert.True(method.IndexOf("_scan.Cancel();", StringComparison.Ordinal) < method.IndexOf("form.SaveAsync(", StringComparison.Ordinal));
    }

    [Fact]
    public void AStoredPicture_IsReadWithTheAgentsRights_AndHidesFileErrors()
    {
        var method = Method(Dialog, "LoadAsync");

        Assert.Contains("Evidence.GetPhotoAsync(picture.PhotoId!, User", method);
        Assert.Matches(@"catch \(Exception ex\) when \(ex is IOException or UnauthorizedAccessException\)[\s\S]*throw new InvalidOperationException\(", method);
    }

    [Fact]
    public void AHolder_IsSetOnlyByAClick()
    {
        Assert.Single(Regex.Matches(Dialog, @"TakeHolder\("));
        Assert.Matches(@"@onclick=""\(\) => _form\.TakeHolder\(holder\)""", Dialog);
    }

    [Fact]
    public void ThePersonBox_FallsBackToTheChosenPerson()
    {
        var picker = Regex.Match(Dialog, @"<MudAutocomplete T=""PlateHolder""[\s\S]*?Disabled=""_busy"">").Value;

        Assert.Contains("CoerceText=\"true\"", picker);
        Assert.Contains("ResetValueOnEmptyText=\"true\"", picker);
    }

    [Theory]
    [InlineData("UseForm")]
    [InlineData("PlateChangedAsync")]
    [InlineData("PersonChangedAsync")]
    [InlineData("PersonNameChangedAsync")]
    [InlineData("FreeNameChangedAsync")]
    [InlineData("ChooseOriginAsync")]
    [InlineData("ApplyScan")]
    public void AHolder_IsLookedUpAgain(string method) => Assert.Contains("SuggestHoldersAsync()", Method(Dialog, method));

    [Fact]
    public void Reloading_AsksBeforeItDiscards()
    {
        Assert.Matches(@"@if \(_error == OperationEvidenceRules\.Changed\)[\s\S]*?@onclick=""ReloadAsync""", Dialog);

        var method = Method(Dialog, "ReloadAsync");
        var question = method.IndexOf("ConfirmDialog.ShowAsync(", StringComparison.Ordinal);
        Assert.True(question >= 0 && question < method.IndexOf("UseForm(", StringComparison.Ordinal));
    }

    [Fact]
    public void Cards_OfferEditingByRight()
    {
        Assert.Matches(@"@if \(protocol\.MayEdit\)\s*\{\s*<button [^\n]*EditAsync\(protocol\)", Panel);
        Assert.Matches(@"@if \(protocol\.MayDelete\)\s*\{\s*<hr />\s*<button [^\n]*DeleteAsync\(protocol\)", Panel);
        Assert.Matches(@"@if \(MayCreate\)\s*\{\s*<div class=""taten"">\s*<button ", Panel);
        Assert.Matches(@"@if \(EvidenceProtocolText\.MayDeposit\(p\)\)\s*\{[\s\S]*?eintrag/neu\?protokoll=\{p\.Id\}", Panel);
    }

    private static string Method(string razor, string name)
        => RazorCode.SplitMembers(razor).Single(m => RazorCode.MemberName(m) == name);

    private static string Source(params string[] parts)
        => File.ReadAllText(Path.GetFullPath(Path.Combine(
            [Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", "Components", "Pages", "Operations", .. parts]))).ReplaceLineEndings("\n");

    private static string Here([CallerFilePath] string here = "") => here;
}
