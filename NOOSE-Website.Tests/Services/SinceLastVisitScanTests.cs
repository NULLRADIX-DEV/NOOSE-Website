using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Structural guard for "new since your last visit" on every record that logs its views and has a timeline section.</summary>
public sealed class SinceLastVisitScanTests
{
    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static List<(string Name, string Text)> RecordsWithATimelineSection()
    {
        var root = SourceRoot();
        Assert.True(Directory.Exists(root), $"Quellordner nicht gefunden: {root}");
        return Directory
            .EnumerateFiles(Path.Combine(root, "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(root, f), Text: File.ReadAllText(f)))
            // without a logged view there is no previous visit to measure against
            .Where(f => f.Text.Contains("Slug=\"historie\"", StringComparison.Ordinal)
                && f.Text.Contains("<TimelinePanel", StringComparison.Ordinal)
                && LogsItsViews(f.Text))
            .ToList();
    }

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
    public void The_records_with_the_line_are_found()
    {
        // if this ever drops, the guards below have quietly stopped guarding anything
        var names = RecordsWithATimelineSection().Select(r => Path.GetFileName(r.Name)).Order().ToArray();

        Assert.Equal(
            ["TaskforceDetail.razor"],
            names);
    }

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
    public void Every_record_reads_the_previous_visit_and_forgets_it_on_the_next_record()
    {
        var offenders = RecordsWithATimelineSection()
            .Where(r => !ReadsThePreviousVisit(r.Text)
                // the page is reused across ids; a missing reset would carry A's visit onto B
                || !Regex.IsMatch(r.Text, @"_since = null;\s*(?:_sinceEntries = null;\s*)?await LoadAsync\(\);"))
            .Select(r => r.Name)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Every_timeline_marks_what_is_new()
    {
        var offenders = RecordsWithATimelineSection()
            .Where(r => Attribute(Tag(r.Text, "TimelinePanel"), "NewSince") != "_since")
            .Select(r => r.Name)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Every_record_shows_the_line_for_itself()
    {
        var offenders = RecordsWithATimelineSection()
            .Where(r =>
            {
                var bar = Tag(r.Text, "SinceLastVisitBar");
                var timeline = Tag(r.Text, "TimelinePanel");
                return bar.Length == 0
                    || Attribute(bar, "Since") != "_since"
                    || Attribute(bar, "EntityType") != Attribute(timeline, "EntityType")
                    || Attribute(bar, "EntityId") != Attribute(timeline, "EntityId");
            })
            .Select(r => r.Name)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_line_is_gated_like_the_timeline_section_itself()
    {
        // the line counts timeline entries; a partner without the timeline must not read them off the line
        const string gate = @"@if \(TabOn\(""historie""\)\)\s*\{\s*";
        var offenders = RecordsWithATimelineSection()
            .Where(r => !Regex.IsMatch(r.Text, gate + "<SinceLastVisitBar")
                || !Regex.IsMatch(r.Text, gate + @"<RecordSection[^>]*Slug=""historie"""))
            .Select(r => r.Name)
            .ToArray();

        Assert.Empty(offenders);
    }
}
