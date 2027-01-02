using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections of the person record and the search inside it.</summary>
public sealed class PersonSectionsTests
{
    private static readonly string[] OldSlugs =
    [
        "steckbrief", "doks", "ueberwachung", "entfuehrungen", "asservate", "oeffentlich", "sachfahndung", "hinweisgeber",
        "anordnungen", "ermittlungen", "einstufung", "gefaehrdung", "fotos", "quellen", "wiedervorlagen",
        "verknuepfungen", "zugehoerigkeit", "kommentare", "zusatzfelder", "historie", "ki-kurzbrief",
    ];

    private static PersonSectionContext Internal() => new("p1", "Milo Varga", MayWrite: true);

    private static PersonSectionContext Partner(params string[]? tabs)
        => new("p1", "Milo Varga", IsPartner: true, VisibleTabs: tabs?.ToHashSet());

    private static string[] Slugs(PersonSectionContext context)
        => PersonSections.For(context).Select(s => s.Slug).ToArray();

    [Fact]
    public void Every_old_section_still_exists_and_keeps_its_address()
    {
        foreach (var slug in OldSlugs)
        {
            Assert.Equal($"/personen/p1?tab={slug}", PersonSections.Find(Internal(), slug).Href);
        }
    }

    [Theory]
    [InlineData("steckbrief")]
    [InlineData("aussehen")]
    [InlineData("fotos")]
    [InlineData("zusatzfelder")]
    [InlineData("gefaehrdung")]
    [InlineData("einstufung")]
    [InlineData("oeffentlich")]
    [InlineData("sachfahndung")]
    [InlineData("doks")]
    public void A_rebuilt_section_opens_for_writers_and_readers_of_the_agency(string slug)
    {
        Assert.Equal(slug, PersonSections.Find(Internal(), slug).Slug);
        Assert.Equal(slug, PersonSections.Find(Internal() with { MayWrite = false }, slug).Slug);
    }

    [Theory]
    [InlineData("steckbrief", "steckbrief")]
    [InlineData("aussehen", "steckbrief")]
    [InlineData("fotos", "fotos")]
    [InlineData("zusatzfelder", "zusatzfelder")]
    [InlineData("gefaehrdung", "gefaehrdung")]
    [InlineData("einstufung", "einstufung")]
    [InlineData("doks", "doks")]
    public void A_partner_opens_it_only_with_its_release(string slug, string release)
    {
        Assert.Equal(slug, PersonSections.Find(Partner(release), slug).Slug);
        Assert.Equal(PersonSections.Overview, PersonSections.Find(Partner("historie"), slug).Slug);
    }

    [Theory]
    [InlineData("oeffentlich")]
    [InlineData("sachfahndung")]
    public void A_partner_never_opens_the_manhunt(string slug)
        => Assert.Equal(PersonSections.Overview, PersonSections.Find(Partner(null), slug).Slug);

    [Fact]
    public void Sections_stand_in_their_groups()
    {
        var groups = PersonSections.For(Internal() with { HasDrugRoutes = true })
            .GroupBy(s => s.Group)
            .ToDictionary(g => g.Key, g => string.Join(' ', g.Select(s => s.Slug)));

        Assert.Equal(new[] { "", "Person", "Akte" }, groups.Keys);
        Assert.Equal("alle-personen  inhalt", groups[""]);
        Assert.Equal("steckbrief aussehen fotos zusatzfelder bearbeiten gefaehrdung einstufung oeffentlich sachfahndung "
            + "verknuepfungen zugehoerigkeit entfuehrungen hinweisgeber orte ueberwachung drogenrouten", groups["Person"]);
        Assert.Equal("historie doks ermittlungen kommentare wiedervorlagen asservate quellen anordnungen ki-kurzbrief", groups["Akte"]);
    }

    [Theory]
    [InlineData("fotos", "steckbrief aussehen fotos zusatzfelder")]
    [InlineData("gefaehrdung", "gefaehrdung einstufung")]
    [InlineData("sachfahndung", "oeffentlich sachfahndung")]
    [InlineData("zugehoerigkeit", "verknuepfungen zugehoerigkeit entfuehrungen hinweisgeber")]
    [InlineData("drogenrouten", "orte ueberwachung drogenrouten")]
    [InlineData("quellen", "asservate quellen anordnungen")]
    [InlineData("wiedervorlagen", "kommentare wiedervorlagen")]
    [InlineData("doks", "doks")]
    public void An_address_opens_the_page_its_section_stands_on(string slug, string page)
    {
        var context = Internal() with { HasDrugRoutes = true };

        Assert.Equal(page, string.Join(' ', SectionPages.Together(PersonSections.For(context), PersonSections.Find(context, slug)).Select(l => l.Slug)));
    }

    [Fact]
    public void A_partner_gets_what_the_record_showed_until_now()
    {
        var released = PartnerTabCatalog.TabSlugs(nameof(Person)).ToList();
        var added = new[] { "alle-personen", "", "inhalt", "aussehen", "orte" };

        Assert.Equal(released.Order(), Slugs(Partner(null)).Except(added).Order());
        Assert.Equal(new[] { "alle-personen", "", "inhalt", "fotos" }, Slugs(Partner("fotos")));
        Assert.Equal(new[] { "alle-personen", "", "inhalt", "steckbrief", "aussehen", "orte" }, Slugs(Partner("steckbrief")));
        Assert.Equal(new[] { "alle-personen", "" }, Slugs(Partner()));
    }

    [Fact]
    public void Editing_and_routes_need_their_condition()
    {
        Assert.DoesNotContain("bearbeiten", Slugs(Internal() with { MayWrite = false }));
        Assert.DoesNotContain("drogenrouten", Slugs(Internal()));
        Assert.Contains("drogenrouten", Slugs(Internal() with { HasDrugRoutes = true }));
        Assert.Equal("/personen/p1/bearbeiten", PersonSections.Find(Internal(), "bearbeiten").Href);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("gibtsnicht")]
    [InlineData("alle-personen")]
    [InlineData("anordnungen")]
    public void Missing_unknown_and_forbidden_sections_give_the_overview(string? tab)
        => Assert.Equal("/personen/p1", PersonSections.Find(Partner(null), tab).Href);

    [Theory]
    [InlineData("Milo Varga", "Milo")]
    [InlineData("Kran", "Kran")]
    [InlineData("Der Lotse", "Der Lotse")]
    [InlineData("Unbekannt 3", "Unbekannt 3")]
    public void Questions_use_the_short_name(string name, string shortName)
    {
        var section = PersonSections.Find(new PersonSectionContext("p1", name), "aussehen");

        Assert.Equal($"Wie sieht {shortName} aus?", section.Question);
    }

    private static SectionEntries Entries(string slug, params EntryView[] entries)
        => new(PersonSections.Find(Internal(), slug), entries);

    [Fact]
    public void Search_groups_hits_by_section_over_title_meta_sub_and_text()
    {
        SectionEntries[] sections =
        [
            Entries("fotos", new EntryView("Lagerhalle 4", "26.12.")),
            Entries("kommentare", new EntryView("Notiz", Sub: "Agent Keller"), new EntryView("Anderes", More: "In der LAGERHALLE gesehen")),
            Entries("quellen", new EntryView("Zeitung")),
        ];

        var hits = RecordPageSearch.Find(sections, "  lagerhalle ");

        Assert.Equal(new[] { "fotos", "kommentare" }, hits.Select(h => h.Section.Slug));
        Assert.Equal("Anderes", Assert.Single(hits[1].Entries).Title);
        Assert.Equal("Notiz", Assert.Single(Assert.Single(RecordPageSearch.Find(sections, "keller")).Entries).Title);
        Assert.Single(RecordPageSearch.Find([Entries("doks", new EntryView("Dok", "Am 24.\u00a0Dezember"))], "24. dez"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("nirgends")]
    public void Search_without_text_or_hits_is_empty(string? search)
        => Assert.Empty(RecordPageSearch.Find([Entries("fotos", new EntryView("Lagerhalle"))], search));
}
