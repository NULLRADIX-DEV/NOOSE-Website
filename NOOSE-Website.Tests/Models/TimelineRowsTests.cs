using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Tests.Models;

/// <summary>The timeline as entries along one path.</summary>
public sealed class TimelineRowsTests
{
    private static TimelineEntry Event(int number, string? href = null, string? image = null)
        => new(new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc).AddHours(number), TimelineCategory.Comment,
            $"Eintrag {number}", "Text", "Falke", href, ImageUrl: image);

    [Fact]
    public void A_long_list_stays_small_on_the_page()
    {
        var events = Enumerable.Range(0, 300).Select(i => Event(i)).ToList();

        var rows = TimelineRows.Of(events, _ => false);
        var size = rows.Sum(r => r.Scene!.ToAttribute().Length) + TimelineRows.Dates(events).Length;

        Assert.Equal(300, rows.Count);
        Assert.All(rows, r => Assert.Equal("pfad", r.Scene!.Kind));
        Assert.InRange(size, 1, 60_000);
    }

    [Fact]
    public void New_events_are_marked()
    {
        var rows = TimelineRows.Of([Event(1), Event(2)], e => e.Title == "Eintrag 2");

        Assert.False(rows[0].Urgent);
        Assert.True(rows[1].Urgent);
        Assert.StartsWith("Neu, ", rows[1].Meta);
    }

    [Fact]
    public void Entries_lead_where_the_service_points_and_never_away()
    {
        var rows = TimelineRows.Of([Event(1, "/personen/p1?tab=doks&dok=d1"), Event(2, "https://evil.example")], _ => false);

        Assert.Equal("/personen/p1?tab=doks&dok=d1", rows[0].Href);
        Assert.Null(rows[1].Href);
    }

    [Fact]
    public void A_photo_without_address_opens_large()
    {
        var row = TimelineRows.Of([Event(1, image: "/dateien/personen/foto/1")], _ => false)[0];

        Assert.Equal("vorschau", row.Scene!.Kind);
        Assert.True(row.Large);
    }

    [Fact]
    public void The_stage_draws_the_long_path()
    {
        var script = File.ReadAllText(Path.Combine(Project(), "wwwroot", "nr", "buehne.js"));

        Assert.Contains("shape.kind === 'pfad'", script, StringComparison.Ordinal);
        Assert.Contains("data-pfad", script, StringComparison.Ordinal);
    }

    private static string Project([System.Runtime.CompilerServices.CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [Fact]
    public void Nothing_chosen_means_everything()
    {
        TimelineEntry[] events = [Event(1), Event(2) with { Category = TimelineCategory.Doc }];

        Assert.Equal(2, TimelineRows.Narrow(events, new HashSet<TimelineCategory>()).Count());
        Assert.Equal("Eintrag 2", Assert.Single(TimelineRows.Narrow(events, new HashSet<TimelineCategory> { TimelineCategory.Doc })).Title);
    }

    [Theory]
    [InlineData("—", "X", "Feld: X")]
    [InlineData("", "X", "Feld: X")]
    [InlineData("X", "—", "Feld: vorher X, jetzt leer")]
    [InlineData("A", "B", "Feld: vorher A, jetzt B")]
    [InlineData("Er kam.", "Er ging.", "Feld: vorher Er kam, jetzt Er ging.")]
    [InlineData("Er kam.", "", "Feld: vorher Er kam, jetzt leer")]
    public void A_change_never_names_an_empty_value(string before, string after, string line)
        => Assert.Equal(line, TimelineRows.Change(new NOOSE_Website.Services.AuditDisplay.FieldChange("Feld", before, after)));
}
