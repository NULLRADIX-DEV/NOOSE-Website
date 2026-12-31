using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Components;

/// <summary>A user's long text stands somewhere in full, not only cut to an entry.</summary>
public sealed class FullTextScanTests
{
    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [Theory]
    [InlineData("Components/DrugRoutes/Nr/RouteStationsSection.razor", "Below=\"Words(s.Description)\"")]
    [InlineData("Components/DrugRoutes/Nr/RouteActivitySection.razor", "Below=\"Note\"")]
    [InlineData("Components/Abductions/Nr/CompromiseSection.razor", "Below=\"Note\"")]
    [InlineData("Components/Own/Nr/OwnRequestsSection.razor", "Below=\"Note\"")]
    [InlineData("Components/Own/Nr/OwnRequestsSection.razor", "MentionWords.LinesAsync(")]
    [InlineData("Components/LeadDesk/Nr/AccountPage.razor", "MentionWords.LinesAsync(")]
    public void A_cut_text_is_shown_whole(string file, string shows)
        => Assert.Contains(shows, File.ReadAllText(Path.Combine(Web(), file)), StringComparison.Ordinal);
}
