using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Components;

/// <summary>Partners are addressed formally on the library pages.</summary>
public sealed class PartnerAddressScanTests
{
    private static string Read(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", relative)));

    [Theory]
    [InlineData("Pages/Documents/DocumentEditor.razor", "_user.IsPartner() ? \"Was möchten Sie festhalten?\" : \"Was willst du festhalten?\"")]
    [InlineData("Library/Nr/DocumentList.razor", "_partner ? \"Was möchten Sie nachlesen?\" : \"Was willst du nachlesen?\"")]
    public void The_heading_follows_the_reader(string file, string heading)
        => Assert.Contains(heading, Read(file), StringComparison.Ordinal);
}
