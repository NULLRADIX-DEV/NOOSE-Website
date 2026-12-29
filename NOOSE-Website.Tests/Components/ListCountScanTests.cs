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

    [Fact]
    public void The_organisation_page_listens()
    {
        Assert.Contains("ListChanged = ListChangedAsync", Read("Organisations/Nr/OrgRecordFrame.razor"));
        Assert.Contains(" Changed=", Assert.Single(Tags(Read("Organisations/Nr/OrgSectionView.razor"), "OrgRelationsSection")));
    }
}
