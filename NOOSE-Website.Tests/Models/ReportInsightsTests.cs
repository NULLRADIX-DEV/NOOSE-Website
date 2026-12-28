using System.Text.Json;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Tests.Models;

/// <summary>What a situation report says, for the leadership, for a partner and out of an old snapshot.</summary>
public sealed class ReportInsightsTests
{
    private static readonly DateTime Made = new(2026, 12, 1, 5, 0, 0, DateTimeKind.Utc);

    private static StatisticsReport Full() => new(
        new DashboardMetrics(42, 9, 5, 3, 7, 4, 6),
        [new("Unbekannt", 30), new("Prüffall", 12)],
        [new("Keine", 20), new("Niedrig", 12), new("Mittel", 6), new("Hoch", 3), new("Kritisch", 1)],
        [new("Lebend", 40), new("Tot", 2)],
        [new("Keine", 5), new("Kritisch", 4)],
        [new("Läuft noch", 3), new("Erschossen", 1)],
        [new("Offen", 2), new("Abgeschlossen", 1)],
        [new("Milo Varga", "P-1", "/personen/m", 81, HazardLevel.Critical)],
        [new("Hafenring", "F-1", "/fraktionen/h", 62, HazardLevel.High)],
        [new(2026, 10, "Okt 26", 4, 3), new(2026, 11, "Nov 26", 6, 8)]);

    private static SituationReportDisplay Report(StatisticsReport report, FinancingReport? money = null, string? by = "Falke")
        => new("r1", "Lagebericht November 2026", Made, by, report, money);

    private static readonly FinancingReport Money = new(1000m, 400m, 5, 3, 1, [new("Weste", 2)], [new("Special Agent", 500m, 600m)]);

    // labels and values of a preview are fields
    private static readonly JsonSerializerOptions Whole = new() { IncludeFields = true };

    private static List<InsightTopic> Topics(IReadOnlyList<ReportChapter> chapters) => chapters.SelectMany(c => c.View.Topics).ToList();

    [Fact]
    public void The_leadership_reads_every_figure_under_the_month()
    {
        var chapters = ReportInsights.Chapters(Report(Full(), Money), partner: false);

        Assert.Equal(["ueberblick", "personen", "fraktionen", "arbeit", "geld"], chapters.Select(c => c.Key));
        Assert.All(chapters, c => Assert.Equal("November 2026", c.View.Question));
        Assert.Equal(["akten", "verlauf", "einstufung", "gefaehrdung", "leben", "spitze", "gefaehrdung", "spitze", "vorgaenge", "massnahmen", "zuschuss",
            "antraege", "budget", "positionen"], Topics(chapters).Select(t => t.Key));
        Assert.Equal("42 Personen, neun Organisationen und fünf Operationen standen in den Akten.", chapters[0].View.Topics[0].Sentence);
        Assert.Equal(["42", "9", "5", "3", "7", "6"], chapters[0].View.Topics[0].Rows.Select(r => r.Figure));
        // the newest month first
        Assert.Equal("November 2026", chapters[0].View.Topics[1].Rows[0].Name);
        Assert.Contains("erzeugt von Falke", chapters[0].View.Topics[0].Note);
        Assert.Equal("/personen/m", chapters[1].View.Topic("spitze").Rows[0].Href);
        // the most dangerous level first
        Assert.Equal("Kritisch", chapters[1].View.Topic("gefaehrdung").Rows[0].Name);
        Assert.True(chapters[4].View.Topic("budget").Rows[0].Urgent);
    }

    [Fact]
    public void A_partner_reads_no_work_load_no_people_no_measures_and_no_author()
    {
        var copy = SituationReportRedaction.ForPartner(Full(), new HashSet<string> { "h" });
        var chapters = ReportInsights.Chapters(Report(copy, Money, by: null), partner: true);

        Assert.Equal(["ueberblick", "personen", "fraktionen", "arbeit"], chapters.Select(c => c.Key));
        var topics = Topics(chapters);
        Assert.DoesNotContain(topics, t => t.Key is "massnahmen" or "zuschuss" or "budget");
        Assert.DoesNotContain("spitze", chapters[1].View.Topics.Select(t => t.Key));
        Assert.Equal("Hafenring", chapters[2].View.Topic("spitze").Rows[0].Name);
        var said = JsonSerializer.Serialize(topics, Whole);
        Assert.DoesNotContain("Milo", said);
        Assert.DoesNotContain("System", said);
        Assert.DoesNotContain("Offene Antr", said);
        Assert.DoesNotContain("Veraltet", said);
        // nor a figure that was only taken out
        Assert.DoesNotContain(topics.SelectMany(t => t.Rows), r => r.End?.Contains("Maßnahme", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_old_snapshot_without_its_later_parts_still_reads(bool partner)
    {
        var chapters = ReportInsights.Chapters(Report(JsonSerializer.Deserialize<StatisticsReport>("{}")!), partner);

        Assert.Equal(4, chapters.Count);
        Assert.All(Topics(chapters), t => Assert.False(string.IsNullOrWhiteSpace(t.Sentence)));
        Assert.Equal("personen", ReportInsights.Chapter(chapters, "personen").Key);
        Assert.Equal("ueberblick", ReportInsights.Chapter(chapters, "gibtsnicht").Key);
    }

    [Fact]
    public void The_archive_of_a_partner_names_no_author()
    {
        IReadOnlyList<SituationReportHead> heads = [new("r1", 2026, 11, "Lagebericht November 2026", Made, null)];

        Assert.DoesNotContain("System", JsonSerializer.Serialize(OfficeInsights.Reports(heads, partner: true), Whole));
        Assert.Contains("System", JsonSerializer.Serialize(OfficeInsights.Reports(heads), Whole));
        Assert.Equal("/lageberichte/r1", OfficeInsights.Reports(heads, partner: true).Topics[0].Rows[0].Href);
    }
}
