using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Public;

namespace NOOSE_Website.Tests.Models;

/// <summary>Counts and search entries of the sections that load their own lists.</summary>
public sealed class PersonSectionEntriesTests
{
    private static readonly Person Person = new() { Id = "p1", Name = "Milo Varga" };

    private static PersonRecordData Data() => new()
    {
        Followups =
        [
            new FollowupItem("f1", new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), "Nachsehen", null, "Falke", false, null, true, true),
            new FollowupItem("f2", new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc), "Erledigtes", null, null, true, null, false, true),
        ],
        Sources = [new Source { Title = "Zeitung", Type = SourceType.Link }],
        Tips = [new TipHistoryRow("t1", "HW-1", TipStatus.Neu, DateTime.UtcNow, "Am Hafen gesehen", "Jo Doe", 0)],
        Abductions = [],
    };

    private static (Dictionary<string, int> Counts, Dictionary<string, List<EntryView>> Entries) Read(PersonSectionContext context)
    {
        var links = PersonSections.For(context);
        var picture = PersonPicture.For(Person, links, false);
        return (PersonEntries.Counts(Person, picture, Data(), null, null, null, false, links),
            PersonEntries.BySection(Person, picture, Data(), null, null, null, false, links));
    }

    [Fact]
    public void Internal_viewers_get_counts_and_entries()
    {
        var (counts, entries) = Read(new PersonSectionContext("p1", "Milo Varga"));

        Assert.Equal(1, counts["wiedervorlagen"]);
        Assert.Equal(1, counts["quellen"]);
        Assert.Equal(1, counts["hinweisgeber"]);
        Assert.Equal(0, counts["entfuehrungen"]);
        Assert.False(counts.ContainsKey("ermittlungen"));
        Assert.Equal(2, entries["wiedervorlagen"].Count);
        Assert.True(entries["wiedervorlagen"][0].Urgent);
        Assert.Equal("/hinweise/t1", entries["hinweisgeber"][0].Href);
    }

    [Fact]
    public void A_partner_reads_nothing_internal()
    {
        var (counts, entries) = Read(new PersonSectionContext("p1", "Milo Varga", IsPartner: true,
            VisibleTabs: new HashSet<string> { "quellen" }));

        Assert.Equal(new[] { "quellen" }, counts.Keys.Intersect(["quellen", "wiedervorlagen", "hinweisgeber", "entfuehrungen"]));
        Assert.False(entries.ContainsKey("hinweisgeber"));
        Assert.False(entries.ContainsKey("wiedervorlagen"));
    }

    [Theory]
    [InlineData("verknuepfungen")]
    [InlineData("zugehoerigkeit")]
    [InlineData("orte")]
    [InlineData("ueberwachung")]
    [InlineData("historie")]
    [InlineData("kommentare")]
    [InlineData("wiedervorlagen")]
    [InlineData("quellen")]
    public void Writers_and_readers_of_the_agency_open_it_partners_only_released(string slug)
    {
        var context = new PersonSectionContext("p1", "Milo Varga", MayWrite: true);

        Assert.Equal(slug, PersonSections.Find(context, slug).Slug);
        Assert.Equal(slug, PersonSections.Find(context with { MayWrite = false }, slug).Slug);
        Assert.Equal(PersonSections.Overview, PersonSections.Find(context with { IsPartner = true, VisibleTabs = new HashSet<string>() }, slug).Slug);
    }

    [Theory]
    [InlineData("entfuehrungen")]
    [InlineData("hinweisgeber")]
    [InlineData("ermittlungen")]
    [InlineData("asservate")]
    [InlineData("anordnungen")]
    [InlineData("ki-kurzbrief")]
    public void A_partner_never_opens_it(string slug)
        => Assert.Equal(PersonSections.Overview,
            PersonSections.Find(new PersonSectionContext("p1", "Milo Varga", IsPartner: true), slug).Slug);

    [Fact]
    public void A_place_is_written_like_any_profile_row()
    {
        var packed = PersonThings.Change(null, null, new ThingRow(ThingKind.Location, "Vespucci Canals", "Treffpunkt"));

        Assert.Equal([("Vespucci Canals", "Treffpunkt")], FieldList.Unpack(packed));
        Assert.Equal(PersonField.Locations, PersonThings.Field(ThingKind.Location));
        Assert.DoesNotContain(PersonThings.Kinds, k => k.Key == nameof(ThingKind.Location));
    }

    [Fact]
    public void A_hundred_connections_start_as_forty_and_stay_small()
    {
        var contacts = Enumerable.Range(0, 100)
            .Select(i => ($"Kontakt Nummer {i}", (string?)$"/personen/{Guid.NewGuid()}"))
            .ToList();
        var all = contacts.Select(c => new EntryView(c.Item1, Href: c.Item2)).ToList();

        var shown = PersonEntries.Linked(all, contacts, PersonEntries.LinkedStep);
        var size = shown.Sum(e => e.Scene!.ToAttribute().Length) + PersonEntries.Web(contacts, -1).ToAttribute().Length;

        Assert.Equal(40, shown.Count);
        Assert.InRange(size, 1, 60_000);
        // the eighteenth entry lights the sixth contact of the second page
        Assert.Equal("Kontakt Nummer 17", shown[17].Title);
        Assert.Equal(5, shown[17].Scene!.Data!["current"]);
        Assert.Equal("Kontakt Nummer 17", shown[17].Scene!.Labels![5].Text);
        Assert.Equal(80, PersonEntries.Linked(all, contacts, 2 * PersonEntries.LinkedStep).Count);
    }

    [Fact]
    public void A_short_reminder_is_said_once()
    {
        var entry = Assert.Single(PersonEntries.Followups(
            [new FollowupItem("f", DateTime.UtcNow, "Nachsehen", null, null, false, null, false, false)]));

        Assert.Equal("Nachsehen", entry.Title);
        Assert.Null(entry.More);
    }
}
