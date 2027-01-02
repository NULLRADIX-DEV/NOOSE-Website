using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;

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
    public void Nine_facts_stand_in_a_fixed_order()
        => Assert.Equal(["Lage", "Gefährdung", "Einstufung", "Freigabe", "Gruppe", "Zuletzt", "Aktenführung",
            "Aktenzeichen", "Geändert"], Labels(Full()));

    [Fact]
    public void A_fully_filled_person_still_shows_keeper_age_and_case_number()
    {
        var facts = PersonFacts.Choose(Full() with { Stale = true, ChangedAt = Now.AddDays(-200) }, Now).Facts;

        Assert.Equal(["Aktenführung", "Stand", "Aktenzeichen"], facts.Skip(6).Select(f => f.Label).ToArray());
    }

    [Fact]
    public void An_empty_record_leaves_no_blank_or_unknown_fact()
    {
        var head = PersonFacts.Choose(new PersonFactInput { CaseNumber = "P-2", ChangedAt = Now }, Now);

        Assert.Equal(["Lage", "Aktenzeichen", "Geändert"], head.Facts.Select(f => f.Label).ToArray());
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
            new Dictionary<string, int> { ["fotos"] = 3, ["orte"] = 0, ["ueberwachung"] = 0, ["kommentare"] = 2, ["wiedervorlagen"] = 1 });

        Assert.Equal(new[] { null, "Person", "Akte" }, blocks.Select(b => b.Title));
        var links = blocks.SelectMany(b => b.Links).ToList();
        var current = Assert.Single(links, l => l.Current);
        Assert.Equal("Steckbrief", current.Label);
        Assert.Equal("/personen/p1?tab=fotos", current.Href);
        // half counted misleads
        Assert.Null(current.Count);
        Assert.Equal(0, links.Single(l => l.Label == "Orte").Count);
        Assert.Equal(3, links.Single(l => l.Label == "Notizen und Reminder").Count);
        Assert.Null(links.Single(l => l.Slug == "doks").Count);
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

        Assert.Equal(new[] { null, "Person" }, blocks.Select(b => b.Title));
        Assert.Equal("Fotos", Assert.Single(blocks[1].Links).Label);
    }

    [Fact]
    public void Loaded_entries_are_counted_only_for_offered_sections()
    {
        var person = new Person { Id = "p1", Name = "Milo Varga" };
        person.Aliases.Add(new PersonAlias { AliasName = "Ghost" });
        var data = new PersonRecordData { Relations = [], Links = new List<LinkDisplay>() };

        var links = Links(new("p1", "Milo Varga", IsPartner: true, VisibleTabs: new HashSet<string> { "steckbrief" }));
        var picture = PersonPicture.For(person, links, profileLoaded: true);

        var sections = PersonEntries.BySection(person, picture, data, null, null, null, true, links);
        Assert.Equal(1, PersonEntries.Counts(person, picture, data, null, null, null, true, links)["steckbrief"]);

        Assert.Equal(["steckbrief"], sections.Keys.Where(k => k is "steckbrief" or "verknuepfungen" or "fotos").ToArray());
        Assert.Equal("Ghost", Assert.Single(sections["steckbrief"]).Title);
    }

    [Fact]
    public void Writers_are_invited_to_describe_a_look_and_readers_see_nothing()
    {
        Assert.Null(PersonEntries.Appearance("p1", null, mayWrite: false));
        Assert.Equal("/personen/p1?tab=aussehen", PersonEntries.Appearance("p1", null, mayWrite: true)!.Href);
    }

    [Theory]
    [InlineData("fotos")]
    [InlineData("steckbrief")]
    public void A_picture_is_made_only_of_what_the_viewer_sees(string released)
    {
        var person = new Person
        {
            Id = "p1", Name = "Milo Varga", ThreatScore = 40,
            Look = new PersonLook { Hair = HairStyle.Short, Beard = BeardStyle.Goatee }.ToJson(),
        };
        person.Photos.Add(new PersonPhoto { Id = "f1", OriginalName = "a.png", CreatedAt = Now });
        var context = new PersonSectionContext("p1", "Milo Varga", IsPartner: true, VisibleTabs: new HashSet<string> { released });
        var links = Links(context);
        var picture = PersonPicture.For(person, links, profileLoaded: true);

        var scenes = PersonSections.All.Select(s => PersonEntries.SectionScene(s.Slug, picture))
            .Append(picture.Portrait)
            .Concat(PersonEntries.BySection(person, picture, new PersonRecordData(), null, null, null, true, links)
                .SelectMany(s => s.Value).Select(e => e.Scene).OfType<Scene>())
            .Select(s => s.ToAttribute())
            .ToList();

        if (released == "fotos")
        {
            Assert.DoesNotContain(scenes, s => s.Contains("\"look\"", StringComparison.Ordinal));
            Assert.Contains(scenes, s => s.Contains("/dateien/personen/foto/f1", StringComparison.Ordinal));
        }
        else
        {
            Assert.DoesNotContain(scenes, s => s.Contains("/dateien/personen/foto/", StringComparison.Ordinal));
            Assert.Contains(scenes, s => s.Contains("\"look\"", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Whoever_is_tied_twice_stands_in_the_web_once()
    {
        (string Name, string? Href)[] contacts = [("Ernesto", "/personen/e"), ("Kane", "/personen/k"), ("Ernesto", "/personen/e"), ("Lamar", null)];

        var again = PersonEntries.Web(contacts, 2);
        var last = PersonEntries.Web(contacts, 3);

        Assert.Equal(["Ernesto", "Kane", "Lamar"], again.Labels!.Select(l => l.Text));
        Assert.Equal(0, again.Data!["current"]);
        Assert.Equal(2, last.Data!["current"]);
    }

    [Fact]
    public void A_hundred_contacts_keep_the_chapter_small()
    {
        var relations = Enumerable.Range(0, 100)
            .Select(i => new RelationDisplay($"r{i}", RelationType.Ally, new string('n', 300), $"o{i}",
                $"Kontakt Nummer {i} mit langem Namen", $"P-{i}"))
            .ToList();

        var entries = PersonEntries.Ties(relations, [], PersonEntries.ChapterLimit);
        var chapter = PersonEntries.Web(entries.Select(e => (e.Title, e.Href)).ToList(), -1);

        Assert.Equal(PersonEntries.ChapterLimit, entries.Count);
        Assert.True(entries.Sum(e => e.Scene!.ToAttribute().Length) + chapter.ToAttribute().Length < 60 * 1024);
        var last = PersonEntries.Ties(relations, [])[99].Scene!;
        Assert.Contains("Kontakt Nummer 99 ", last.ToAttribute(), StringComparison.Ordinal);
        Assert.True(last.Labels!.Count <= PersonEntries.DrawnLimit);
    }

    [Fact]
    public void A_photo_entry_opens_full_screen()
    {
        var person = new Person { Id = "p1" };
        person.Photos.Add(new PersonPhoto { Id = "f1", OriginalName = "a\"<b>.png", CreatedAt = Now });

        var entry = Assert.Single(PersonEntries.Photos([.. person.Photos]));

        Assert.True(entry.Large);
        Assert.Equal("vorschau", entry.Scene!.Kind);
    }
}
