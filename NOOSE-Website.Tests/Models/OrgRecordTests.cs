using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Parties;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections, facts, gated content, rows and list rules of person groups and parties.</summary>
public sealed class OrgRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static readonly string[] Internal =
    [
        "", "inhalt", "stammdaten", "einstufung", "zusatzfelder", "ki-kurzbrief", "bearbeiten", "mitglieder", "agents",
        "beziehungen", "doks", "aktivitaeten", "entfuehrungen", "fotos", "quellen", "historie", "kommentare", "wiedervorlagen",
    ];

    private static readonly string[] PartyInternal = Internal.Where(s => s is not ("aktivitaeten" or "entfuehrungen")).ToArray();

    private static OrgSectionContext Context(bool partner = false, params string[] released)
        => new("x1", "Hafen", partner, MayWrite: !partner, VisibleTabs: partner ? released.ToHashSet() : null);

    private static IReadOnlyList<SectionLink> GroupLinks(bool partner = false, params string[] released)
        => GroupSections.For(Context(partner, released));

    private static IReadOnlyList<SectionLink> PartyLinks(bool partner = false, params string[] released)
        => PartySections.For(Context(partner, released));

    private static PersonGroup Group() => new()
    {
        Id = "x1", Name = "Hafen", CaseNumber = "G-1", Kind = GroupsKind.Grouping, EstimatedMemberCount = 8,
        Photos = [new PersonGroupPhoto { Id = "p1", OriginalName = "a.png", IsTitleImage = true }],
    };

    private static readonly OrgTexts Texts = new("Schmuggel.", "Arbeiter am Terminal.", "Intern.");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_internal_side_list_keeps_every_section(bool party)
    {
        var links = party ? PartyLinks() : GroupLinks();

        Assert.Equal(new[] { "alle-akten" }.Concat(party ? PartyInternal : Internal), links.Select(l => l.Slug));
        Assert.Equal(new[] { "", "Akte", "Struktur", "Ermittlung", "Anhänge", "Verlauf" }, links.Select(l => l.Group).Distinct());
    }

    [Theory]
    [InlineData(nameof(PersonGroup))]
    [InlineData(nameof(Party))]
    public void A_partner_gets_exactly_the_released_sections(string type)
    {
        var releasable = PartnerTabCatalog.All.Single(t => t.TypeKey == type).Tabs.Select(t => t.Slug).ToArray();
        var party = type == nameof(Party);
        IReadOnlyList<SectionLink> Links(params string[] released) => party ? PartyLinks(true, released) : GroupLinks(true, released);

        foreach (var slug in (party ? PartyInternal : Internal).Where(s => s is not ("" or "inhalt")))
        {
            Assert.Equal(releasable.Contains(slug), Links(slug).Any(l => l.Slug == slug));
        }
        Assert.DoesNotContain(Links(), l => l.Slug == OrgSections.Search);
        var context = Context(true, releasable);
        Assert.Equal("", party ? PartySections.Find(context, "agents").Slug : GroupSections.Find(context, "agents").Slug);
    }

    [Fact]
    public void A_group_picture_holds_only_what_the_viewer_may_know()
    {
        var all = GroupPicture.For(Group(), Texts, GroupLinks(), partner: false, listed: 2);
        Assert.Equal("Arbeiter am Terminal.", all.Summary);
        Assert.Equal(2, all.MemberCount);
        Assert.Equal(8, all.Estimated);
        Assert.Equal("vorschau", all.Image.Kind);

        var bare = GroupPicture.For(Group(), Texts, GroupLinks(true), partner: true, listed: 2);
        Assert.Null(bare.Summary);
        Assert.Empty(bare.Photos);
        Assert.Empty(bare.MasterEntries());
        Assert.Equal("Gruppierung", bare.Kind);

        // the released member list still tells no number in head and picture
        var released = GroupPicture.For(Group(), Texts, GroupLinks(true, "mitglieder"), partner: true, listed: 80);
        Assert.Null(released.MemberCount);
        Assert.Null(released.Estimated);
        Assert.Equal(GroupPicture.For(Group(), Texts, GroupLinks(true), partner: true).Image.ToAttribute(), released.Image.ToAttribute());
    }

    [Fact]
    public void Remarks_of_a_party_come_with_the_master_data_only()
    {
        var party = new Party { Id = "x1", Name = "Liste", CaseNumber = "PT-1" };

        var all = PartyPicture.For(party, Texts, PartyLinks(), partner: false, listed: 2);
        Assert.Equal("Intern.", all.Remarks);
        Assert.Equal(["Ziele", "Beschreibung", "Bemerkungen"], all.MasterEntries().Select(e => e.Title));
        Assert.Equal(2, all.MemberCount);

        var partner = PartyPicture.For(party, Texts, PartyLinks(true, "mitglieder"), partner: true, listed: 2);
        Assert.Null(partner.Remarks);
        Assert.Null(partner.MemberCount);
    }

    [Fact]
    public void The_head_keeps_its_facts_in_order()
    {
        var facts = OrgFacts.Choose(new OrgFactInput
        {
            Classification = Classification.SuspicionCase, Members = 4, Estimated = 8, Leads = [new("a1", "Habicht")],
            Freshness = new OrgFreshness(RecencyLevel.Fresh, Now), Archived = true,
        }, Now);

        Assert.Equal(["Einstufung", "Mitglieder", "Ermittlungsleitung", "Stand", "Freigabe"], facts.Facts.Select(f => f.Label));
        Assert.Equal("4 von 8 erfasst", facts.Facts[1].Value);
        Assert.Contains("archiviert", Assert.Single(facts.Notices).Text);
        Assert.Empty(OrgFacts.Choose(new OrgFactInput { IsPartner = true }, Now).Facts);
    }

    [Fact]
    public void The_side_list_counts_and_the_search_reads_only_loaded_shown_lists()
    {
        var picture = GroupPicture.For(Group(), Texts, GroupLinks(), partner: false, listed: 1);
        var data = new OrgRecordData { Members = [new OrgMember("m1", "p1", "Carlos", "P-1", "Kurier", false, false, Now)] };

        var counts = OrgRecordEntries.Counts(picture, data, null, GroupLinks());
        Assert.Equal(1, counts["mitglieder"]);
        Assert.Equal(1, counts["fotos"]);
        Assert.False(counts.ContainsKey("doks"));

        var found = OrgRecordEntries.BySection(picture, data, null, [], GroupLinks());
        Assert.Equal(["stammdaten", "mitglieder"], found.Select(s => s.Section.Slug));
        Assert.DoesNotContain(OrgRecordEntries.BySection(picture, data, null, [], GroupLinks(true, "stammdaten")),
            s => s.Section.Slug == "mitglieder");
    }

    [Fact]
    public void A_row_tells_partners_no_number()
    {
        var source = new OrgRowSource("x1", "/personengruppen/x1", "Hafen", "Gruppierung", 4, Classification.SuspicionCase,
            DocumentClassification.None, RecencyLevel.Stale, Now, false);

        var row = OrgRows.View(source, nameof(PersonGroup), null, partner: false);
        Assert.Equal("4 Mitglieder", row.Place);
        Assert.Equal(RecencyLevelDisplay.Name(RecencyLevel.Stale), row.Status);
        Assert.Equal(Scenes.Group(4).ToAttribute(), row.Scene.ToAttribute());

        var partner = OrgRows.View(source, nameof(PersonGroup), null, partner: true);
        Assert.Equal(string.Empty, partner.Place);
        Assert.Equal(Scenes.Group(null).ToAttribute(), partner.Scene.ToAttribute());
    }

    [Fact]
    public void List_presets_orders_and_the_detailed_filter_agree()
    {
        foreach (var preset in GroupListPresets.For(partner: false))
        {
            Assert.Equal(preset.Filter, OrgFilterDraft.From(preset.Filter).ToGroupFilter());
            Assert.Equal(preset.Key, GroupListPresets.KeyOf(preset.Filter, false));
        }
        foreach (var preset in PartyListPresets.For(partner: false))
        {
            Assert.Equal(preset.Filter, OrgFilterDraft.From(preset.Filter).ToPartyFilter());
        }
        Assert.Equal(ArchiveFilter.Including, new PartyListFilter().Query(new(0, 50, [], "liste")).Archive);
        Assert.Equal(ArchiveFilter.Active, new GroupListFilter(Kind: GroupsKind.Grouping).Query(new(0, 50, [], "a")).Archive);
        Assert.Empty(OrgListOrders.Sorts("gibt-es-nicht"));
        Assert.Equal("name", Assert.Single(OrgListOrders.Sorts("name")).Key);
    }

    [Fact]
    public void The_editors_know_a_change_and_a_double_member()
    {
        var loaded = new PersonGroupInput { Name = "Hafen" };
        var input = new PersonGroupInput { Name = "Hafen" };
        Assert.False(OrgEditorRules.IsDirty(input, loaded));
        input.Targets = "Mehr.";
        Assert.True(OrgEditorRules.IsDirty(input, loaded));
        Assert.Equal(OrgEditorRules.NameMissing, OrgEditorRules.NameProblem(new PartyInput()));

        var added = new OrgMemberInput(string.Empty, "Carlos", "Carlos", null, false);
        Assert.True(OrgEditorRules.IsListed([(string.Empty, "carlos")], added));
        Assert.False(OrgEditorRules.IsListed([("p1", null)], added));
    }
}
