using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Rights of the process pages, and nothing naming the applicant in the blind correction.</summary>
public sealed class ApplicationProcessScanTests
{
    private static string Read(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", relative)));

    [Theory]
    [InlineData("Pages/Recruiting/Bewerbungen.razor")]
    [InlineData("Pages/Recruiting/TestBuilder.razor")]
    [InlineData("Pages/Recruiting/BlindKorrektur.razor")]
    [InlineData("Pages/Recruiting/BewerbungVorlagenEditor.razor")]
    [InlineData("Pages/Recruiting/StellenEditor.razor")]
    public void Every_page_stays_behind_the_staffing_policy(string page)
        => Assert.Contains("@attribute [Authorize(Policy = Policies.Staffing)]", Read(page), StringComparison.Ordinal);

    [Theory]
    [InlineData("Pages/Recruiting/Shared/SperrenPanel.razor", "_mayWrite = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/Shared/VorlagenPanel.razor", "_mayWrite = _user.MayStaffingWrite();")]
    [InlineData("Recruiting/Nr/ApplicationTestsSection.razor", "_mayWrite = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/Shared/StellenPanel.razor", "_mayWrite = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/StellenEditor.razor", "_mayWrite = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/Shared/BewertungskategorienPanel.razor", "_mayEdit = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/Shared/AutomatikPanel.razor", "_mayEdit = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/TestBuilder.razor", "_canWrite = _user.MayStaffingWrite();")]
    [InlineData("Pages/Recruiting/BlindKorrektur.razor", "_canWrite = _user.MayWrite();")]
    [InlineData("Pages/Recruiting/BewerbungVorlagenEditor.razor", "_mayWrite = _user.MayStaffingWrite();")]
    public void Every_section_keeps_its_right(string file, string gate)
        => Assert.Contains(gate, Read(file), StringComparison.Ordinal);

    [Fact]
    public void The_blind_correction_links_the_application_only_once_closed()
    {
        var page = Read("Pages/Recruiting/BlindKorrektur.razor");

        var link = Assert.Single(Regex.Matches(page, @"_assignment\.BewerbungId"));
        var gate = page.IndexOf("@if (closed)", StringComparison.Ordinal);
        Assert.True(gate >= 0 && gate < link.Index && link.Index < page.IndexOf("siehst du nach dem Abschluss", StringComparison.Ordinal));
        Assert.Contains("var closed = _assignment.GradedAt is not null;", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pages/Recruiting/BlindKorrektur.razor")]
    [InlineData("Common/Shared/TestGradingView.razor")]
    [InlineData("Common/Shared/TestGradingItem.razor")]
    public void Nothing_of_the_blind_correction_reads_the_applicant(string file)
        => Assert.DoesNotMatch(@"IBewerbungService|CaseNumber|ApplicantName|ApplicantUserId|\bLook\b|Portrait|\.Bewerbung\.", Read(file));
}
