using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Structural guard for "new since your last visit" on every record that logs its views and has a timeline section.</summary>
public sealed class SinceLastVisitScanTests
{
    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static bool LogsItsViews(string text)
        => text.Contains("AccessLog.LogViewAsync(", StringComparison.Ordinal)
            || text.Contains("OpenService.OpenAsync(", StringComparison.Ordinal);

    private static bool ReadsThePreviousVisit(string text)
        => text.Contains("_since = await AccessLog.PreviousVisitAsync(", StringComparison.Ordinal)
            || Regex.IsMatch(text, @"_since = \w+\.PreviousVisit;");

    private static string Attribute(string tag, string name)
        => Regex.Match(tag, $"{name}=\"([^\"]+)\"").Groups[1].Value;

    private static string Tag(string text, string component)
        => Regex.Match(text, $"<{component}\\b[^>]*/>").Value;

    [Fact]
    public void The_person_record_says_the_news_in_its_urgent_lines_and_marks_the_timeline()
    {
        var people = Path.Combine(SourceRoot(), "Components");
        var page = File.ReadAllText(Path.Combine(people, "Pages", "People", "PersonDetail.razor")).ReplaceLineEndings("\n");
        var section = File.ReadAllText(Path.Combine(people, "People", "Nr", "PersonSectionView.razor"));

        Assert.True(LogsItsViews(page));
        Assert.True(ReadsThePreviousVisit(page));
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;\s*await LoadAsync\(\);", page);
        // a partner without the timeline reads nothing off the line
        Assert.Matches(@"TabOn\(""historie""\)\s*\? RecordVisits\.PreloadNewAsync\(", page);
        Assert.Contains("Urgency.GetWithNewsAsync(", page, StringComparison.Ordinal);
        Assert.Contains("Since=\"_since\"", page, StringComparison.Ordinal);
        Assert.Equal("Since", Attribute(Tag(section, "TimelinePanel"), "NewSince"));
    }

    [Fact]
    public void The_operation_record_does_the_same()
    {
        var components = Path.Combine(SourceRoot(), "Components");
        var page = File.ReadAllText(Path.Combine(components, "Pages", "Operations", "OperationDetail.razor")).ReplaceLineEndings("\n");
        var section = File.ReadAllText(Path.Combine(components, "Operations", "Nr", "OperationSectionView.razor"));

        Assert.True(LogsItsViews(page));
        Assert.True(ReadsThePreviousVisit(page));
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;\s*await LoadAsync\(\);", page);
        Assert.Matches(@"TabOn\(""historie""\)\)\s*\{[^}]*RecordVisits\.PreloadNewAsync\(", page);
        Assert.Contains("Urgency.GetWithNewsAsync(", page, StringComparison.Ordinal);
        Assert.Contains("Since=\"_since\"", page, StringComparison.Ordinal);
        Assert.Equal("Since", Attribute(Tag(section, "TimelinePanel"), "NewSince"));
    }

    [Fact]
    public void The_organisation_records_do_the_same()
    {
        var components = Path.Combine(SourceRoot(), "Components");
        var page = File.ReadAllText(Path.Combine(components, "Organisations", "Nr", "OrgRecordFrame.razor")).ReplaceLineEndings("\n");
        var section = File.ReadAllText(Path.Combine(components, "Organisations", "Nr", "OrgSectionView.razor"));

        Assert.True(LogsItsViews(page));
        Assert.True(ReadsThePreviousVisit(page));
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;\s*await LoadAsync\(\);", page);
        Assert.Matches(@"TabOn\(""historie""\)\s*\? RecordVisits\.PreloadNewAsync\(", page);
        Assert.Contains("Urgency.GetWithNewsAsync(", page, StringComparison.Ordinal);
        Assert.Contains("Since=\"_since\"", page, StringComparison.Ordinal);
        Assert.Equal("Since", Attribute(Tag(section, "TimelinePanel"), "NewSince"));
    }

    [Fact]
    public void The_file_records_do_the_same()
    {
        var components = Path.Combine(SourceRoot(), "Components");
        var page = File.ReadAllText(Path.Combine(components, "Records", "Nr", "FileRecordFrame.razor")).ReplaceLineEndings("\n");
        var section = File.ReadAllText(Path.Combine(components, "Records", "Nr", "FileSharedSection.razor"));

        Assert.True(LogsItsViews(page));
        Assert.True(ReadsThePreviousVisit(page));
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;\s*await LoadAsync\(\);", page);
        Assert.Matches(@"TabOn\(""historie""\)\)\s*\{[^}]*RecordVisits\.PreloadNewAsync\(", page);
        Assert.Contains("Urgency.GetWithNewsAsync(", page, StringComparison.Ordinal);
        Assert.Contains("Since=\"_since\"", page, StringComparison.Ordinal);
        Assert.Equal("Since", Attribute(Tag(section, "TimelinePanel"), "NewSince"));
    }

    [Fact]
    public void The_taskforce_record_does_the_same()
    {
        var components = Path.Combine(SourceRoot(), "Components");
        var page = File.ReadAllText(Path.Combine(components, "Pages", "Taskforces", "TaskforceDetail.razor")).ReplaceLineEndings("\n");

        Assert.True(LogsItsViews(page));
        Assert.True(ReadsThePreviousVisit(page));
        Assert.Matches(@"_since = null;\s*_sinceEntries = null;\s*await LoadAsync\(\);", page);
        Assert.Matches(@"TabOn\(""historie""\)\)\s*\{[^}]*RecordVisits\.PreloadNewAsync\(", page);
        Assert.Contains("Urgency.GetWithNewsAsync(", page, StringComparison.Ordinal);
        Assert.Contains("Since=\"_since\"", page, StringComparison.Ordinal);
        Assert.Equal("Since", Attribute(Tag(File.ReadAllText(Path.Combine(components, "Records", "Nr", "FileSharedSection.razor")),
            "TimelinePanel"), "NewSince"));
    }
}
