using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections, facts and the gated content of the operation record.</summary>
public sealed class OperationRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static readonly string[] Internal =
    [
        "", "inhalt", "stammdaten", "einstufung", "zusatzfelder", "bearbeiten", "einsatztagebuch", "historie", "kommentare",
        "wiedervorlagen", "agents", "beziehungen", "beweisprotokolle", "quellen", "ki-kurzbrief",
    ];

    // what a unit can release
    private static readonly string[] Releasable =
        ["stammdaten", "beziehungen", "einstufung", "quellen", "wiedervorlagen", "kommentare", "zusatzfelder", "historie"];

    private static OperationSectionContext Context(bool partner = false, params string[] released)
        => new("op1", "Nachtschicht", partner, MayWrite: !partner,
            VisibleTabs: partner ? released.ToHashSet() : null);

    private static IReadOnlyList<SectionLink> Links(bool partner = false, params string[] released)
        => OperationSections.For(Context(partner, released));

    private static Operation Record() => new()
    {
        Id = "op1", Title = "Nachtschicht", Type = "Razzia", CaseNumber = "OP-1", Location = "Lagerhalle 4",
    };

    private static OperationBody Body() => new("Zugriff auf die Halle.", "Zwei Festnahmen.", "Funkkanal 3", "Haftbefehl", "LSPD", "Waffen");

    [Fact]
    public void The_internal_side_list_keeps_every_section()
    {
        Assert.Equal(new[] { "alle-operationen" }.Concat(Internal), Links().Select(l => l.Slug));
        Assert.Equal(new[] { "", "Einsatz", "Ablauf", "Beteiligte", "Beweise", "Akte" }, Links().Select(l => l.Group).Distinct());
    }

    [Theory]
    [MemberData(nameof(Slugs))]
    public void A_partner_gets_a_section_only_when_it_is_released(string slug)
    {
        var released = Releasable.Contains(slug);

        Assert.Equal(released, Links(true, slug).Any(l => l.Slug == slug));
        Assert.Equal(released ? slug : "", OperationSections.Find(Context(true, slug), slug).Slug);
        Assert.DoesNotContain(Links(true, Releasable.Where(r => r != slug).ToArray()), l => l.Slug == slug);
    }

    public static TheoryData<string> Slugs()
    {
        var data = new TheoryData<string>();
        foreach (var slug in Internal.Where(s => s is not ("" or "inhalt")))
        {
            data.Add(slug);
        }
        return data;
    }

    [Fact]
    public void Missing_unknown_and_forbidden_values_show_the_overview()
    {
        foreach (var tab in new[] { null, "gibt-es-nicht", "agents", "beweisprotokolle", "einsatztagebuch", "alle-operationen" })
        {
            Assert.Equal("", OperationSections.Find(Context(true, Releasable), tab).Slug);
        }
        Assert.Equal("agents", OperationSections.Find(Context(), "agents").Slug);
    }

    [Fact]
    public void A_partner_without_any_release_has_nothing_to_search()
        => Assert.DoesNotContain(Links(true), l => l.Slug == OperationSections.Search);

    [Fact]
    public void Questions_and_addresses_name_the_operation()
    {
        var link = OperationSections.Find(Context(), "stammdaten");

        Assert.Equal("Worum geht es bei Nachtschicht?", link.Question);
        Assert.Equal("/operationen/op1?tab=stammdaten", link.Href);
    }

    [Fact]
    public void Texts_and_place_stay_away_without_the_master_section()
    {
        var picture = OperationPicture.For(Record(), Body(), Links(true, "historie"), isPartner: true);

        Assert.False(picture.Master);
        Assert.Null(picture.Place);
        Assert.Null(picture.Summary);
        Assert.Null(picture.Result);
        Assert.Null(picture.Legitimation);
        Assert.Empty(OperationEntries.Master(picture));
        Assert.Empty(OperationEntries.Result(picture, []));
    }

    [Fact]
    public void A_released_partner_reads_the_texts_but_never_the_grounds()
    {
        var picture = OperationPicture.For(Record(), Body(), Links(true, "stammdaten"), isPartner: true);

        Assert.Equal("Lagerhalle 4", picture.Place);
        Assert.Equal("Zwei Festnahmen.", picture.Result);
        Assert.Null(picture.Legitimation);
        Assert.DoesNotContain(OperationEntries.Result(picture, []), e => e.Title == "Grundlage");
    }

    [Fact]
    public void The_search_of_a_partner_finds_nothing_of_hidden_sections()
    {
        var links = Links(true, "kommentare");
        var data = new OperationRecordData
        {
            Comments = [new Comment { Text = "Treffen um drei" }],
            Links = [new LinkDisplay("l", "Person", "p", null, "Geheimer Name")],
            Agents = [new OperationAgent { AgentId = "a" }],
            Log = [],
            Protocols = [],
        };
        var picture = OperationPicture.For(Record(), Body(), links, isPartner: true);

        var sections = OperationEntries.BySection("op1", picture, data, [], [], links);

        Assert.Equal("kommentare", Assert.Single(sections).Section.Slug);
        Assert.Empty(RecordPageSearch.Find(sections, "Lagerhalle"));
        Assert.Empty(RecordPageSearch.Find(sections, "Geheimer"));
    }

    [Fact]
    public void The_facts_stand_in_the_order_of_the_overview()
    {
        var facts = OperationFacts.Choose(new OperationFactInput
        {
            Status = OperationStatus.Running, Start = Now, Place = "Kai", Leads = [new("a1", "Falke")],
            Classification = Classification.SuspicionCase, ChangedAt = Now,
        }, Now).Facts;

        Assert.Equal(new[] { "Status", "Beginn", "Ende", "Ort", "Leitung", "Freigabe", "Einstufung", "Geändert" },
            facts.Select(f => f.Label));
        Assert.Equal("Offen", facts[2].Value);
    }

    [Fact]
    public void A_fully_filled_operation_still_shows_its_classification()
    {
        var facts = OperationFacts.Choose(new OperationFactInput
        {
            Status = OperationStatus.Completed, Start = Now.AddDays(-2), End = Now.AddDays(-1), Place = "Kai",
            Leads = [new("a1", "Falke")], Secrecy = DocumentClassification.Leadership,
            Classification = Classification.SuspicionCase, ChangedAt = Now, Stale = true,
        }, Now).Facts;

        Assert.Equal("Einstufung", facts[^1].Label);
    }

    [Fact]
    public void A_partner_gets_no_place_and_no_open_clearance()
    {
        var facts = OperationFacts.Choose(new OperationFactInput { IsPartner = true, ChangedAt = Now }, Now).Facts;

        Assert.Equal(new[] { "Status", "Beginn", "Ende", "Geändert" }, facts.Select(f => f.Label));
    }

    [Fact]
    public void Archive_and_age_are_sentences_above_the_facts()
    {
        var notices = OperationFacts.Choose(new OperationFactInput
        {
            Archived = true, ArchiveReason = "Doppelt", Stale = true, ChangedAt = Now.AddDays(-200),
        }, Now).Notices;

        Assert.Equal(2, notices.Count);
        Assert.Contains("Grund: Doppelt", notices[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Involved_records_stand_organisations_first()
    {
        List<LinkDisplay> links =
        [
            new("1", "Person", "p", "Zeuge", "Alpha"),
            new("2", "Faction", "f", null, "Zulu"),
        ];

        Assert.Equal(new[] { "Zulu", "Alpha" }, OperationEntries.Involved(links).Select(e => e.Title));
    }

    [Fact]
    public void The_log_reads_newest_first()
    {
        List<OperationLogLine> log =
        [
            new(new OperationLogEntry { CreatedAt = Now.AddHours(-2), AuthorName = "Wolf" }, [new MentionSegment(false, "Erste")]),
            new(new OperationLogEntry { CreatedAt = Now.AddHours(-1), IsAddendum = true }, [new MentionSegment(false, "Zweite")]),
        ];

        var entries = OperationEntries.Log(log);

        Assert.Equal(new[] { "Zweite", "Erste" }, entries.Select(e => e.Title));
        Assert.Contains("Nachtrag", entries[0].Sub, StringComparison.Ordinal);
    }

    [Fact]
    public void An_untouched_form_is_clean_and_a_title_is_needed()
    {
        var start = new OperationInput();

        Assert.False(OperationEditorRules.IsDirty(new OperationInput(), start));
        Assert.True(OperationEditorRules.IsDirty(new OperationInput { Title = "x" }, start));
        Assert.Equal(OperationEditorRules.TitleMissing, OperationEditorRules.TitleProblem(start));
    }

    [Fact]
    public void A_moment_survives_the_date_field()
    {
        var stored = new DateTime(2026, 12, 27, 8, 30, 0, DateTimeKind.Utc).ToString("o");

        Assert.Equal(stored, MomentText.FromField(MomentText.ToField(stored)));
        Assert.Null(MomentText.FromField(""));
        Assert.Equal("", MomentText.ToField(null));
    }
}
