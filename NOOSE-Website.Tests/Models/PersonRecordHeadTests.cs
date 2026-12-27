using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>Facts, sentences, side list and entries of the person record.</summary>
public sealed class PersonRecordHeadTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static PersonFactInput Full() => new()
    {
        CaseNumber = "P-1", Score = 80, Classification = Classification.SuspicionCase,
        Secrecy = DocumentClassification.Leadership, Group = "Vagos", SeenAt = Now.AddDays(-1), SeenPlace = "Elysian Island",
        Keeper = "Falke", ChangedAt = Now,
    };

    private static string[] Labels(PersonFactInput input)
        => PersonFacts.Choose(input, Now).Facts.Select(f => f.Label).ToArray();

    [Fact]
    public void Six_facts_stand_in_a_fixed_order()
        => Assert.Equal(["Lage", "Gefährdung", "Einstufung", "Freigabe", "Gruppe", "Zuletzt"], Labels(Full()));

    [Fact]
    public void An_empty_record_leaves_no_blank_or_unknown_fact()
    {
        var head = PersonFacts.Choose(new PersonFactInput { CaseNumber = "P-2", ChangedAt = Now }, Now);

        Assert.Equal(["Lage", "Aktenzeichen"], head.Facts.Select(f => f.Label).ToArray());
        Assert.Equal("Auf freiem Fuß", head.Facts[0].Value);
        Assert.Empty(head.Notices);
    }

    [Fact]
    public void A_wanted_fugitive_reads_urgent()
    {
        var fact = PersonFacts.Choose(new PersonFactInput { Wanted = true, Life = LifeStatus.Fugitive }, Now).Facts[0];

        Assert.True(fact.Urgent);
        Assert.StartsWith("Zur Fahndung, ", fact.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void States_that_change_what_one_may_do_are_sentences_above_the_facts()
    {
        var notices = PersonFacts.Choose(new PersonFactInput
        {
            Archived = true, ArchiveReason = "Doppelt", PublicCaseNumber = "F-7", InformantHref = "/informanten/i1",
        }, Now).Notices;

        Assert.Equal(3, notices.Count);
        Assert.Contains("Grund: Doppelt", notices[0].Text, StringComparison.Ordinal);
        Assert.Contains("F-7", notices[1].Text, StringComparison.Ordinal);
        Assert.Equal("/informanten/i1", notices[2].Href);
    }

    private static IReadOnlyList<SectionLink> Links(PersonSectionContext context) => PersonSections.For(context);

    [Fact]
    public void The_side_list_groups_marks_and_counts()
    {
        var blocks = RecordSideList.Build(Links(new("p1", "Milo Varga", MayWrite: true)), "fotos",
            new Dictionary<string, int> { ["fotos"] = 3, ["orte"] = 0 });

        Assert.Equal(new[] { null, "Steckbrief", "Gefahr", "Umfeld", "Orte", "Verlauf", "Unterlagen" }, blocks.Select(b => b.Title));
        var current = Assert.Single(blocks.SelectMany(b => b.Links), l => l.Current);
        Assert.Equal("Fotos", current.Label);
        Assert.Equal(3, current.Count);
        Assert.Equal(0, blocks.SelectMany(b => b.Links).Single(l => l.Slug == "orte").Count);
        Assert.Null(blocks.SelectMany(b => b.Links).Single(l => l.Slug == "doks").Count);
    }

    [Fact]
    public void A_junior_reader_gets_every_section_but_the_editor()
    {
        var slugs = RecordSideList.Build(Links(new("p1", "Milo Varga")), "").SelectMany(b => b.Links).Select(l => l.Slug).ToArray();

        Assert.DoesNotContain("bearbeiten", slugs);
        Assert.Contains("ermittlungen", slugs);
    }

    [Fact]
    public void A_partner_sees_only_released_sections_and_their_groups()
    {
        var blocks = RecordSideList.Build(Links(new("p1", "Milo Varga", IsPartner: true,
            VisibleTabs: new HashSet<string> { "fotos" })), "");

        Assert.Equal(new[] { null, "Steckbrief" }, blocks.Select(b => b.Title));
        Assert.Equal(["fotos"], blocks[1].Links.Select(l => l.Slug).ToArray());
    }

    [Fact]
    public void Loaded_entries_are_counted_only_for_offered_sections()
    {
        var person = new Person { Id = "p1", Name = "Milo Varga" };
        person.Aliases.Add(new PersonAlias { AliasName = "Ghost" });
        var data = new PersonRecordData { Relations = [], Links = new List<LinkDisplay>() };

        var sections = PersonEntries.BySection(person, data, null, null, null, true,
            Links(new("p1", "Milo Varga", IsPartner: true, VisibleTabs: new HashSet<string> { "steckbrief" })));

        Assert.Equal(["steckbrief"], sections.Keys.Where(k => k is "steckbrief" or "verknuepfungen" or "fotos").ToArray());
        Assert.Equal("Ghost", Assert.Single(sections["steckbrief"]).Title);
    }

    [Fact]
    public void Writers_are_invited_to_describe_a_look_and_readers_see_nothing()
    {
        Assert.Null(PersonEntries.Appearance("p1", null, mayWrite: false));
        Assert.Equal("/personen/p1?tab=aussehen", PersonEntries.Appearance("p1", null, mayWrite: true)!.Href);
    }

    [Fact]
    public void A_photo_entry_opens_full_screen()
    {
        var person = new Person { Id = "p1" };
        person.Photos.Add(new PersonPhoto { Id = "f1", OriginalName = "a\"<b>.png", CreatedAt = Now });

        var entry = Assert.Single(PersonEntries.Photos(person));

        Assert.True(entry.Large);
        Assert.Equal("vorschau", entry.Scene!.Kind);
    }
}
