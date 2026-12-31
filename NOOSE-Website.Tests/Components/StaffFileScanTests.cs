using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>The personnel file keeps every action behind its check and loads only what it offers.</summary>
public sealed class StaffFileScanTests
{
    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Page() => File.ReadAllText(Path.Combine(Web(), "Components", "Pages", "Personnel", "PersonnelFileDetail.razor"))
        .ReplaceLineEndings("\n");

    private static IEnumerable<string> StaffFiles() => Directory.GetFiles(Path.Combine(Web(), "Components", "Staff", "Nr"), "*.razor");

    private static string Menu()
    {
        var page = Page();
        var start = page.IndexOf("<MoreMenu>", StringComparison.Ordinal);
        var end = page.IndexOf("</MoreMenu>", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "no menu");
        return page[start..end];
    }

    [Theory]
    [InlineData("_rights.ServiceId && next != StaffStep.ServiceId", "/ausweis")]
    [InlineData("_access.Personnel", "/druck?tage=")]
    [InlineData("_access.Personnel", "<FollowButton ")]
    [InlineData("_access.Personnel", "<JobCreateButton ")]
    [InlineData("_compromised.Count > 0", "<CompromisedBadge ")]
    [InlineData("_rights.HandOver && next != StaffStep.HandOver", "HandOverAsync")]
    [InlineData("_rights.RemovePicture", "RemovePictureAsync")]
    [InlineData("_rights.Reinstate", "ReinstateAsync")]
    [InlineData("_rights.EndPartner", "EndPartnerAsync")]
    [InlineData("_rights.Dismiss", "DismissAsync")]
    public void An_action_keeps_its_check(string check, string action)
        => Assert.Matches($@"@if \({Regex.Escape(check)}\)\n\s*\{{[^}}]*(\{{[^}}]*\}}[^}}]*)*{Regex.Escape(action)}", Menu());

    [Fact]
    public void Evaluations_are_only_asked_for_who_may_read_them()
    {
        var page = Page();

        Assert.Matches(@"var evaluations = _access\.Evaluations \?", page);
        Assert.Matches(@"var blocks = _access\.Evaluations && _rights\.Promote\n\s*\?", page);
        Assert.Single(Regex.Matches(page, @"GetEvaluationsAsync\("));
        Assert.Single(Regex.Matches(page, @"GetPromotionBlocksAsync\("));
        Assert.Matches(@"@if \(_access\.Personnel && !string\.IsNullOrWhiteSpace\(agent\.TerminationReason\)\)", page);
    }

    [Fact]
    public void The_overview_is_read_again_after_another_section()
    {
        var page = Page();

        Assert.Matches(@"if \(Active\.Slug != OrgSections\.Overview\)\n\s*\{\n\s*_overviewOf = null;\n\s*return;", page);
        // newest read wins
        Assert.Contains("var mine = ++_overviewLoad;", page, StringComparison.Ordinal);
        Assert.Contains("mine != _overviewLoad", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Sections_come_from_the_offered_links_only()
    {
        var page = Page();

        Assert.Contains("var link = Active;", page, StringComparison.Ordinal);
        Assert.Contains("StaffRecord.Find(links, Tab)", page, StringComparison.Ordinal);
        Assert.Contains("@switch (link.Slug)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("RecordSectionRail", page, StringComparison.Ordinal);
        Assert.DoesNotContain("RecordHead", page, StringComparison.Ordinal);
    }

    [Fact]
    public void No_page_of_the_area_uses_the_old_blocks()
    {
        string[] old = ["<MudTabs", "<MudPaper", "<MudTable", "<MudSimpleTable", "<MudDataGrid", "<StatTile", "<PageHeader", "<RecordHead", "<RecordSection", "<MudIcon", "<MudText "];
        var files = StaffFiles().ToList();

        Assert.True(files.Count >= 35, $"only {files.Count} files found");
        Assert.Empty(files.SelectMany(f => old.Where(File.ReadAllText(f).Contains).Select(o => $"{Path.GetFileName(f)}: {o}")));
    }

    [Fact]
    public void A_dismissal_takes_two_steps_and_a_typed_word()
    {
        var sheet = File.ReadAllText(Path.Combine(Web(), "Components", "Staff", "Nr", "TerminationSheet.razor"));

        Assert.Contains("private int _step = 1;", sheet, StringComparison.Ordinal);
        Assert.Contains("!ChallengeWord.Matches(_typed, _challenge)", sheet, StringComparison.Ordinal);
        Assert.Contains("\"Jetzt übergeben?\"", File.ReadAllText(Path.Combine(Web(), "Components", "Staff", "Nr", "HandoverSheet.razor")), StringComparison.Ordinal);
    }
}
