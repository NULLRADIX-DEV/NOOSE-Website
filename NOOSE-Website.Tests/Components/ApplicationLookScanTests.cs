using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>The applicant's look stays internal: nothing the applicant reads names it.</summary>
public sealed class ApplicationLookScanTests
{
    private static readonly Regex Look = new(@"\bLook\b|\bPersonLook\b|Aussehen", RegexOptions.Compiled);

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [Fact]
    public void Portal_pages_and_applicant_texts_never_touch_the_look()
    {
        var files = Directory.GetFiles(Path.Combine(Project(), "Components", "Pages", "Portal"), "*.razor", SearchOption.AllDirectories)
            .Append(Path.Combine(Project(), "Components", "Pages", "Recruiting", "Shared", "BewerbungssperreCard.razor"))
            .Append(Path.Combine(Project(), "Services", "BewerbungTemplateRenderer.cs"))
            .Append(Path.Combine(Project(), "Services", "Recruiting", "ApplicantDmTexts.cs"))
            .Append(Path.Combine(Project(), "Services", "Recruiting", "ApplicantDmNotifier.cs"))
            .ToList();
        // guards the path
        Assert.True(files.Count >= 5, $"only {files.Count} files found");

        Assert.Empty(files.Where(f => Look.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName));
    }
}
