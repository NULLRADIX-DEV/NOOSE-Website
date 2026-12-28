using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows and pictures of the public pages say what is published and nothing else.</summary>
public sealed class PublicRowsTests
{
    private static readonly DateTime Day = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static PublicWantedCard Card(PublicWantedKind kind = PublicWantedKind.Fahndung, bool photo = false, HazardLevel level = HazardLevel.High)
        => new("FIB-F-0001", kind, "Milo Varga", "Kastanie", photo, level, Day, [new("Bewaffnet", "rot"), new("Fluchtgefahr", "gelb")]);

    [Fact]
    public void A_notice_leads_to_its_page_and_names_its_warnings()
    {
        var row = PublicRows.Notice(Card(), new PublicBounty(5000m, IsCap: true));

        Assert.Equal("/gesucht/FIB-F-0001", row.Href);
        Assert.StartsWith("bis ", row.Meta);
        Assert.Equal("Fahndung, Gefahr hoch, alias Kastanie", row.Sub);
        Assert.Equal("Bewaffnet, Fluchtgefahr", row.More);
        // the colour of a warning stays inside
        Assert.DoesNotContain("rot", row.Scene!.ToAttribute());
    }

    [Theory]
    [InlineData(PublicWantedKind.Fahndung, true, "vorschau")]
    [InlineData(PublicWantedKind.Fahndung, false, "frage")]
    [InlineData(PublicWantedKind.Vermisst, false, "frage")]
    [InlineData(PublicWantedKind.Fahrzeug, false, "ding")]
    [InlineData(PublicWantedKind.Waffe, false, "ding")]
    public void A_notice_shows_its_photo_or_a_figure_but_never_a_face_from_the_record(PublicWantedKind kind, bool photo, string expected)
    {
        var scene = PublicScenes.Notice(kind, "FIB-F-0001", "Milo Varga", photo);

        Assert.Equal(expected, scene.Kind);
        Assert.DoesNotContain("marken", scene.ToAttribute());
        Assert.DoesNotContain("look", scene.ToAttribute());
        if (photo)
        {
            Assert.Contains("/gesucht/FIB-F-0001/foto", scene.ToAttribute());
        }
    }

    [Fact]
    public void A_closed_notice_leads_nowhere()
    {
        var row = PublicRows.Closed(new("FIB-F-0002", PublicWantedKind.Fahrzeug, "LS 8820", false, Day));

        Assert.Null(row.Href);
        Assert.Equal("Sichergestellt, FIB-F-0002", row.Sub);
    }

    [Fact]
    public void The_start_page_names_the_situation_and_two_warnings()
    {
        PublicWarningCard Warning(int i) => new($"Warnung {i}", "<p>Text</p>", null, Day);

        var quiet = PublicRows.Urgent(new(PublicSituationLevel.Niedrig, "", Day, null), []);
        Assert.False(Assert.Single(quiet).Pressing);

        var loud = PublicRows.Urgent(new(PublicSituationLevel.Hoch, "", Day, null), [Warning(1), Warning(2), Warning(3)]);
        Assert.Equal(["Gefahrenlage: DEFCON 3", "Warnung 1", "Warnung 2", "Alle 3 Warnungen"], loud.Select(u => u.Title));
        Assert.Empty(PublicRows.Urgent(null, []));
    }

    [Theory]
    [InlineData(PublicSituationLevel.Niedrig, 20, "5")]
    [InlineData(PublicSituationLevel.Hoch, 60, "3")]
    [InlineData(PublicSituationLevel.Kritisch, 100, "1")]
    public void The_ring_fills_with_the_situation(PublicSituationLevel level, int percent, string middle)
    {
        var scene = PublicScenes.Situation(level);

        Assert.Equal(percent, scene.Data!["percent"]);
        Assert.Equal(middle, scene.Data["middle"]);
    }

    [Fact]
    public void A_figure_that_is_not_published_is_not_drawn()
    {
        Assert.Equal("auge", PublicScenes.Closed(new(4, null, 10, null, null, null)).Kind);
        Assert.Equal("auge", PublicScenes.Closed(new(0, 0, null, null, null, null)).Kind);
        Assert.Equal("ring", PublicScenes.Closed(new(1, 3, null, null, null, null)).Kind);
    }
}
