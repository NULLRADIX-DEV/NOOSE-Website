using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections, facts, gated content, member steps and list rules of the faction pages.</summary>
public sealed class FactionRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static readonly string[] Internal =
    [
        "", "inhalt", "stammdaten", "einstufung", "gefaehrdung", "zusatzfelder", "ki-kurzbrief", "oeffentlich", "bearbeiten", "mitglieder",
        "agents", "bestaende", "beziehungen", "doks", "aktivitaeten", "informanten", "entfuehrungen", "asservate-mitglieder",
        "fotos", "quellen", "historie", "kommentare", "wiedervorlagen",
    ];

    private static readonly string[] Releasable = PartnerTabCatalog.All.First(t => t.TypeKey == nameof(Faction))
        .Tabs.Select(t => t.Slug).ToArray();

    private static OrgSectionContext Context(bool partner = false, params string[] released)
        => new("f1", "Vagos", partner, MayWrite: !partner, VisibleTabs: partner ? released.ToHashSet() : null);

    private static IReadOnlyList<SectionLink> Links(bool partner = false, params string[] released)
        => FactionSections.For(Context(partner, released));

    private static Faction Record() => new()
    {
        Id = "f1", Name = "Vagos", Kind = "Gang", CaseNumber = "F-1", Radio = "12.4", RecognitionColor = "#F9A825",
        ThreatScore = 62, EstimatedMemberCount = 120,
        Photos = [new FactionPhoto { Id = "p1", OriginalName = "a.png", IsTitleImage = true }],
    };

    private static FactionBody Body() => new("Rancho", "Drogenhandel.", "Älteste Bande.",
        [new FactionRank { Designation = "Boss", Order = 1 }], [new FactionWeaponStock { Designation = "Pistole" }], []);

    [Fact]
    public void The_internal_side_list_keeps_every_section()
    {
        Assert.Equal(new[] { "alle-akten" }.Concat(Internal), Links().Select(l => l.Slug));
        Assert.Equal(new[] { "", "Akte", "Struktur", "Ermittlung", "Anhänge", "Verlauf" }, Links().Select(l => l.Group).Distinct());
    }

    [Fact]
    public void A_partner_gets_exactly_the_released_sections()
    {
        foreach (var slug in Internal.Where(s => s is not ("" or "inhalt")))
        {
            Assert.Equal(Releasable.Contains(slug), Links(true, slug).Any(l => l.Slug == slug));
        }
        Assert.DoesNotContain(Links(true), l => l.Slug == OrgSections.Search);
        Assert.Equal("", FactionSections.Find(Context(true, Releasable), "informanten").Slug);
        Assert.Equal("informanten", FactionSections.Find(Context(), "informanten").Slug);
        Assert.Equal("", FactionSections.Find(Context(), "gibt-es-nicht").Slug);
    }

    [Fact]
    public void The_picture_holds_only_what_the_sections_show()
    {
        var all = FactionPicture.For(Record(), Body(), Links());
        Assert.Equal("12.4", all.Radio);
        Assert.Equal("Älteste Bande.", all.Summary);
        Assert.Equal(["Boss"], all.Ranks);
        Assert.Single(all.Weapons);
        Assert.Single(all.Photos);
        Assert.Equal(62, all.Score);
        Assert.Equal(120, all.Estimated);
        Assert.Equal("vorschau", all.Image.Kind);

        var bare = FactionPicture.For(Record(), Body(), Links(true));
        Assert.Null(bare.Radio);
        Assert.Null(bare.Summary);
        Assert.Empty(bare.Ranks);
        Assert.Empty(bare.Weapons);
        Assert.Empty(bare.Photos);
        Assert.Null(bare.Score);
        Assert.Null(bare.Estimated);
        Assert.Equal("gruppe", bare.Image.Kind);
        // the number stays hidden in the picture too
        Assert.Equal(3, FactionPicture.For(Record(), Body(), Links(true), 80).Image.Data!["heads"]);
        Assert.Empty(FactionEntries.Master(bare));
    }

    [Fact]
    public void The_head_keeps_nine_facts_in_order_and_hides_what_is_not_told()
    {
        var input = new FactionFactInput
        {
            ShowsHazard = true, Score = 62, Classification = Classification.SuspicionCase, Members = 4, Estimated = 120,
            Leads = [new("a1", "Habicht")], Bad = true, Colour = "#F9A825", Radio = "12.4", IssuingTimes = "20 Uhr",
        };

        var facts = FactionFacts.Choose(input, Now).Facts;

        Assert.Equal(new[] { "Gefährdung", "Einstufung", "Mitglieder", "Ermittlungsleitung", "Kennzeichen", "Freigabe", "Erkennungsfarbe", "Funk", "Aufstellung" },
            facts.Select(f => f.Label));
        Assert.Equal("4 von 120 erfasst", facts[2].Value);
        var partner = FactionFacts.Choose(new FactionFactInput { IsPartner = true }, Now).Facts;
        Assert.Empty(partner);
        Assert.DoesNotContain(FactionFacts.Choose(input with { State = true }, Now).Facts, f => f.Label == "Gefährdung");
    }

    [Fact]
    public void Archived_records_say_so_above_the_facts()
        => Assert.Contains("archiviert",
            Assert.Single(FactionFacts.Choose(new FactionFactInput { Archived = true }, Now).Notices).Text);

    private static OrgMember Member(int i, string? rank = null, bool lead = false, bool suspected = false)
        => new($"m{i}", $"p{i}", $"Name {i:000}", $"P-{i}", rank, lead, suspected, Now);

    [Fact]
    public void Members_are_searched_narrowed_and_listed_with_suspects_last()
    {
        var members = new[] { Member(1, "Boss", lead: true), Member(2, "Soldado", suspected: true), Member(3), Member(4, "Soldado") };

        Assert.Equal(["m1", "m3", "m4", "m2"], MemberList.Ordered(members).Select(m => m.Id));
        Assert.Equal(["m2", "m4"], MemberList.Filter(members, null, "Soldado").Select(m => m.Id));
        Assert.Equal(["m3"], MemberList.Filter(members, null, MemberList.NoRank).Select(m => m.Id));
        Assert.Equal(["m4"], MemberList.Filter(members, "name p-4", null).Select(m => m.Id));
        Assert.Equal(new[] { "", "Boss", "Soldado", MemberList.NoRank }, MemberList.Ranks(members).Select(r => r.Key));
    }

    [Fact]
    public void Member_entries_come_in_steps_and_light_the_web()
    {
        var members = Enumerable.Range(0, 300).Select(i => Member(i)).ToList();

        var first = MemberList.Entries(members, 0, MemberList.Step);
        var second = MemberList.Entries(members, MemberList.Step, MemberList.Step);

        Assert.Equal(MemberList.Step, first.Count);
        Assert.Equal("Name 050", second[0].Title);
        Assert.Equal("/personen/p50", second[0].Href);
        Assert.Equal("netz", second[0].Scene!.Kind);
    }

    [Fact]
    public void List_presets_and_the_detailed_filter_agree()
    {
        foreach (var preset in FactionListPresets.For(partner: false))
        {
            Assert.Equal(preset.Filter, FactionFilterDraft.From(preset.Filter).ToFilter());
            Assert.Equal(preset.Key, FactionListPresets.KeyOf(preset.Filter, false));
        }
        Assert.Equal(ArchiveFilter.Including,
            new FactionListFilter().Query(new(0, 50, [], "vagos")).Archive);
        Assert.Equal(ArchiveFilter.Active,
            new FactionListFilter(BadOnly: true).Query(new(0, 50, [], "vagos")).Archive);
        Assert.Equal("gefaehrdung", Assert.Single(FactionListOrders.Sorts("gibt-es-nicht")).Key);
        Assert.Empty(FactionListOrders.Sorts("neu"));
    }

    [Fact]
    public void The_editor_knows_a_change()
    {
        var loaded = new FactionInput { Name = "Vagos" };
        var input = new FactionInput { Name = "Vagos" };
        Assert.False(FactionEditorRules.IsDirty(input, loaded));

        input.Radio = "12.4";
        Assert.True(FactionEditorRules.IsDirty(input, loaded));
        Assert.Equal(FactionEditorRules.NameMissing, FactionEditorRules.NameProblem(new FactionInput()));
    }

    [Fact]
    public void The_side_list_counts_only_loaded_lists()
    {
        var picture = FactionPicture.For(Record(), Body(), Links());
        var data = new FactionRecordData { Members = [Member(1)] };

        var counts = FactionEntries.Counts(picture, data, null, Links());

        Assert.Equal(1, counts["mitglieder"]);
        Assert.Equal(1, counts["fotos"]);
        Assert.DoesNotContain("bestaende", counts.Keys);
        Assert.DoesNotContain("doks", counts.Keys);
    }
}
