using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Cash, requests and absences keep every action behind its check and nothing of the old frame.</summary>
public sealed class MoneyPagesScanTests
{
    private static readonly string[] Folders =
    [
        "Components/Supply/Nr", "Components/Pages/Kasse", "Components/Pages/Financing", "Components/Pages/Food", "Components/Pages/Absences",
        "Components/Pages/Financing/Shared", "Components/Pages/Food/Shared", "Components/Pages/Absences/Shared",
    ];

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string path) => File.ReadAllText(Path.Combine(Web(), path)).ReplaceLineEndings("\n");

    [Fact]
    public void No_page_of_the_area_uses_the_old_blocks()
    {
        string[] old = ["<MudTabs", "<MudPaper", "<MudTable", "<MudSimpleTable", "<MudDataGrid", "<MudAlert", "<StatTile", "<PageHeader", "<RecordHead", "<RecordSection", "<MudIcon", "<MudText ", "<MudButton"];
        var files = Folders.SelectMany(f => Directory.GetFiles(Path.Combine(Web(), f), "*.razor"))
            // printed as before
            .Where(f => !f.EndsWith("Print.razor", StringComparison.Ordinal))
            .ToList();

        Assert.True(files.Count >= 30, $"only {files.Count} files found");
        Assert.Empty(files.SelectMany(f => old.Where(File.ReadAllText(f).Contains).Select(o => $"{Path.GetFileName(f)}: {o}")));
    }

    [Theory]
    [InlineData("Components/Pages/Financing/FinancingRequestDetail.razor", "_rights.OwnOpen", "WithdrawAsync")]
    [InlineData("Components/Pages/Financing/FinancingRequestDetail.razor", "_rights.Decide && request.Status == FinancingStatus.Approved", "RevokeAsync")]
    [InlineData("Components/Pages/Financing/FinancingRequestDetail.razor", "_rights.Decide && request.Status == FinancingStatus.Paid", "CancelPaymentAsync")]
    [InlineData("Components/Pages/Financing/FinancingRequestDetail.razor", "_rights.Delete", "DeleteAsync")]
    [InlineData("Components/Pages/Food/FoodRequestDetail.razor", "_rights.OwnOpen", "WithdrawAsync")]
    [InlineData("Components/Pages/Food/FoodRequestDetail.razor", "_rights.Decide && request.Status == FoodRequestStatus.Approved", "RevokeAsync")]
    [InlineData("Components/Pages/Food/FoodRequestDetail.razor", "_rights.Decide && request.Status == FoodRequestStatus.Issued", "CancelIssueAsync")]
    [InlineData("Components/Pages/Food/FoodRequestDetail.razor", "_rights.Delete", "DeleteAsync")]
    [InlineData("Components/Pages/Kasse/KassenBuchungDetail.razor", "_mayManage", "DeleteAsync")]
    [InlineData("Components/Supply/Nr/BookingTemplatePage.razor", "_mayManage", "EditAsync(null)")]
    [InlineData("Components/Supply/Nr/CatalogPage.razor", "MayManage && Shelves is not null", "OnAdd")]
    [InlineData("Components/Supply/Nr/CashPage.razor", "User.MayWrite()", "NewAddress")]
    [InlineData("Components/Supply/Nr/OwnFinancingPage.razor", "User.MayWrite()", "/finanzierungen/neu")]
    [InlineData("Components/Supply/Nr/OwnFoodPage.razor", "User.MayWrite()", "/verpflegung/neu")]
    [InlineData("Components/Duty/Nr/AbsenceMonthPage.razor", "User.MayWrite()", "FileAsync")]
    [InlineData("Components/Duty/Nr/OwnAbsencesPage.razor", "User.MayWrite()", "FileAsync")]
    public void An_action_keeps_its_check(string page, string check, string action)
        => Assert.Matches($@"@?if \({Regex.Escape(check)}\)\n\s*\{{[^}}]*(\{{[^}}]*\}}[^}}]*)*{Regex.Escape(action)}", Read(page));

    [Theory]
    [InlineData("Components/Supply/Nr/BookingTemplatePage.razor")]
    [InlineData("Components/Supply/Nr/FinancingCatalogPage.razor")]
    [InlineData("Components/Supply/Nr/FoodCatalogPage.razor")]
    [InlineData("Components/Supply/Nr/BudgetsPage.razor")]
    [InlineData("Components/Supply/Nr/FoodLimitsPage.razor")]
    public void Settings_change_only_for_leadership_that_may_write(string page)
        => Assert.Contains("_mayManage = User.IsLeadership() && User.MayWrite();", Read(page), StringComparison.Ordinal);

    [Fact]
    public void Budget_and_cash_are_only_read_for_who_decides()
    {
        var page = Read("Components/Pages/Financing/FinancingRequestDetail.razor");

        Assert.Matches(@"if \(_rights\.Decide\)\n\s*\{\n\s*parts\.Add\(RecordPart\.Of\(c => DecisionBasisAsync", page);
        Assert.Single(Regex.Matches(page, @"GetBalanceAsync\("));
        // stock only while handing out is possible
        Assert.Contains("if (_rights.Issue && loaded.Status == FoodRequestStatus.Approved)", Read("Components/Pages/Food/FoodRequestDetail.razor"), StringComparison.Ordinal);
        // the note of a colleague never reaches the sheet
        Assert.Contains("showReason: row.AgentId == User.GetAgentId()", Read("Components/Duty/Nr/AbsenceMonthPage.razor"), StringComparison.Ordinal);
        Assert.Contains("AbsenceViewScope.Team", Read("Components/Duty/Nr/AbsenceMonthPage.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_opens_only_what_its_side_list_offers()
        => Assert.All(new[]
        {
            ("Components/Pages/Kasse/KassePage.razor", "AreaPages.Cash"), ("Components/Pages/Financing/FinancingPage.razor", "AreaPages.Financing"),
            ("Components/Pages/Food/FoodPage.razor", "AreaPages.Food"), ("Components/Pages/Absences/MyAbsences.razor", "AreaPages.Absences"),
        }, p =>
        {
            Assert.Contains($"var page = {p.Item2}.Known(Tab, _user);", Read(p.Item1), StringComparison.Ordinal);
            Assert.Contains("switch (page)", Read(p.Item1), StringComparison.Ordinal);
        });
}
