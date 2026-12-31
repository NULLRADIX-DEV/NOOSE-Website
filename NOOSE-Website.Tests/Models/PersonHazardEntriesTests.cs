using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Threat;

namespace NOOSE_Website.Tests.Models;

/// <summary>Entries of the section "Gefährdung".</summary>
public sealed class PersonHazardEntriesTests
{
    private static readonly ThreatScoreDetail Detail = new()
    {
        PartialScores =
        [
            new ThreatPartialScore("Maßnahmen", 1, 30, 40, ["2 Doks"]),
            new ThreatPartialScore("Waffen", 0, 0, 20, []),
            new ThreatPartialScore("Umfeld", 1, 10, 20, []),
        ],
    };

    private static ThreatScorePoint Point(int day, int? score)
        => new(new DateTime(2026, 6, day, 12, 0, 0, DateTimeKind.Utc), score, null);

    private static int Current(NOOSE_Website.Models.Nr.EntryView entry) => (int)entry.Scene!.Data!["current"]!;

    [Fact]
    public void Reasons_light_their_share_and_the_course_follows()
    {
        var entries = PersonEntries.Hazard(Detail, 40, 72, [Point(1, 20), Point(2, null), Point(3, 40)]);

        Assert.Equal(["Maßnahmen", "Waffen", "Umfeld", "Entwicklung", "Wie sicher ist der Wert?"], entries.Select(e => e.Title));
        Assert.Equal([0, -1, 1], entries.Take(3).Select(Current));
        Assert.Equal("30 von 40 Punkten", entries[0].Meta);
        Assert.Equal("Gestiegen", entries[3].Meta);
        Assert.Contains("von 20 auf 40, 2 Bewertungen", entries[3].Sub);
        Assert.Equal("kurve", entries[3].Scene!.Kind);
        Assert.Equal("72 %", entries[4].Meta);
    }

    [Fact]
    public void One_rating_is_no_course()
    {
        var entries = PersonEntries.Hazard(null, 10, null, [Point(1, 10)]);

        var entry = Assert.Single(entries);
        Assert.Equal("Noch kein Verlauf", entry.Meta);
        Assert.Null(PersonEntries.Trend([Point(1, 10)]));
    }

    [Fact]
    public void Without_a_score_there_is_nothing()
        => Assert.Empty(PersonEntries.Hazard(Detail, null, 50, []));
}
