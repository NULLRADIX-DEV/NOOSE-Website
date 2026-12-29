using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>A written list reaches the record page, which counts it beside the section.</summary>
public sealed class ListCountScanTests
{
    private static string Read(string path, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", path)));

    private static List<string> Tags(string text, string name)
        => Regex.Matches(text, $@"<{name}\b(?:""[^""]*""|[^>""])*>").Select(m => m.Value).ToList();

    [Theory]
    [InlineData("People/Nr/PersonSectionView.razor")]
    [InlineData("Operations/Nr/OperationSectionView.razor")]
    [InlineData("Organisations/Nr/OrgSectionView.razor")]
    [InlineData("Records/Nr/FileSharedSection.razor")]
    public void Every_list_panel_of_a_record_reports_its_writes(string view)
    {
        var text = Read(view);
        foreach (var panel in new[] { "CommentPanel", "FollowupPanel", "SourcesPanel" })
        {
            Assert.Contains(" Changed=", Assert.Single(Tags(text, panel)));
        }
    }

    [Theory]
    [InlineData("Pages/People/PersonDetail.razor", "PersonSectionView")]
    [InlineData("Pages/Operations/OperationDetail.razor", "OperationSectionView")]
    [InlineData("Records/Nr/FileRecordFrame.razor", "FileSharedSection")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "FileSharedSection")]
    public void Every_record_page_listens(string page, string view)
        => Assert.Contains(" ListChanged=", Assert.Single(Tags(Read(page), view)));

    [Theory]
    [InlineData("People/Nr/PersonSectionView.razor", "PersonLinksSection")]
    [InlineData("Operations/Nr/OperationSectionView.razor", "OperationInvolvedSection")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "RecordLinkedSection")]
    public void Every_relation_section_reports_its_writes(string view, string section)
        => Assert.Contains(" Changed=", Assert.Single(Tags(Read(view), section)));

    [Theory]
    [InlineData("People/Nr/PersonLinksSection.razor")]
    [InlineData("Operations/Nr/OperationInvolvedSection.razor")]
    [InlineData("Records/Nr/RecordLinkedSection.razor")]
    public void A_relation_section_only_loads_quietly_on_opening(string section)
    {
        // opening and reloading
        Assert.Equal(2, Regex.Matches(Read(section), @"await LoadAsync\(\);").Count);
        Assert.Matches(@"await LoadAsync\(\);\s+await Changed\.InvokeAsync\(\);", Read(section));
    }

    [Theory]
    [InlineData("Pages/People/PersonDetail.razor", "\"ties\" => _data.Links")]
    [InlineData("Pages/Operations/OperationDetail.razor", "\"ties\" => _data.Links")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "\"links\" => _data.Links")]
    public void A_record_page_knows_the_relations_it_counts(string page, string known)
        => Assert.Contains(known, Read(page));

    [Theory]
    [InlineData("Operations/Nr/OperationSectionView.razor", "OperationAgentsSection")]
    [InlineData("Operations/Nr/OperationSectionView.razor", "OperationEvidenceSection")]
    [InlineData("Organisations/Nr/OrgSectionView.razor", "RecordAgentsSection")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "TaskforceAgentsSection")]
    [InlineData("Pages/Cases/CaseDetail.razor", "RecordAgentsSection")]
    [InlineData("Pages/Evidence/EvidenceEntryDetail.razor", "CommentPanel")]
    [InlineData("Pages/Evidence/EvidenceItemDetail.razor", "CommentPanel")]
    [InlineData("Pages/Calendar/AppointmentDetail.razor", "CommentPanel")]
    [InlineData("Pages/Calendar/AppointmentDetail.razor", "SourcesPanel")]
    [InlineData("Pages/Jobs/JobDetail.razor", "CommentPanel")]
    [InlineData("Pages/Jobs/JobDetail.razor", "SourcesPanel")]
    [InlineData("Pages/Meetings/MeetingDetail.razor", "CommentPanel")]
    [InlineData("Pages/Meetings/MeetingDetail.razor", "SourcesPanel")]
    public void Every_counted_section_reports_its_writes(string view, string section)
        => Assert.Contains(" Changed=", Assert.Single(Tags(Read(view).Replace("\r\n", "\n").Replace("\n", " "), section)));

    [Theory]
    [InlineData("Pages/Operations/OperationDetail.razor", "\"agents\" => _data.Agents")]
    [InlineData("Pages/Operations/OperationDetail.razor", "\"protocols\" => _data.Protocols")]
    [InlineData("Organisations/Nr/OrgRecordFrame.razor", "\"agents\" => _data.Agents")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "\"agents\" => _data.Agents")]
    public void A_record_page_knows_the_agents_it_counts(string page, string known)
        => Assert.Contains(known, Read(page));

    [Theory]
    [InlineData("Organisations/Nr/OrgSectionView.razor", "Args.ListChanged(\"agents\")")]
    [InlineData("Pages/Taskforces/TaskforceDetail.razor", "ListChangedAsync(\"agents\")")]
    public void A_changed_agent_refreshes_lead_and_count(string page, string call)
    {
        var body = Regex.Match(Read(page), @"Task AgentsChangedAsync\(\)\s*\{(?<body>[^}]*)\}").Groups["body"].Value;
        Assert.Contains(call, body);
        Assert.Contains("Lead", body);
    }

    [Fact]
    public void The_organisation_page_listens()
    {
        Assert.Contains("ListChanged = ListChangedAsync", Read("Organisations/Nr/OrgRecordFrame.razor"));
        Assert.Contains(" Changed=", Assert.Single(Tags(Read("Organisations/Nr/OrgSectionView.razor"), "OrgRelationsSection")));
    }
}
