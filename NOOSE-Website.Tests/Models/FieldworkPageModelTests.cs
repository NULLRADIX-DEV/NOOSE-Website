using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Filters, orders and sentences of the evidence room and the warrants.</summary>
public sealed class FieldworkPageModelTests
{
    private static readonly DateTime At = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    private static EvidenceItemDisplay Item(string name, int onHand, string? category = null)
        => new(new EvidenceItem { Id = name, Name = name, Category = category }, onHand);

    private static EvidenceEntryDisplay Entry(string id, EvidenceEntryType type, DateTime at, params (string Item, int Quantity)[] lines)
        => new(new EvidenceEntry { Id = id, CaseNumber = $"ASS-{id}", Type = type, Timestamp = at }, "FIB", null, "Habicht",
            lines.Select(l => new EvidenceLineDisplay(l.Item, l.Item, false, l.Quantity)).ToList());

    private static WarrantView Signable(string id, WarrantState state, bool maySign = false, string? investigation = null)
        => new(new Warrant
        {
            Id = id, CaseNumber = $"AN-{id}", PersonId = "p", Subject = "Wohnung", LegalBasis = "§ 1", InvestigationId = investigation,
            CreatedAt = At, ValidityDays = 3, RequesterName = "Wolf", Justification = "Grund",
        }, state, "Otto Offen", "P-1", null, null, MaySign: maySign);

    [Fact]
    public void Empty_stock_hides_unless_asked_and_a_negative_one_always_shows()
    {
        Assert.False(EvidenceStock.Matches(Item("a", 0), new(), null));
        Assert.True(EvidenceStock.Matches(Item("a", 0), new(ShowZero: true), null));
        Assert.True(EvidenceStock.Matches(Item("a", -2), new(), null));
        Assert.False(EvidenceStock.Matches(Item("a", 1, "Waffen"), new(EvidenceCategories.None), null));
        Assert.True(EvidenceStock.Matches(Item("Pistole", 1), new(), "pist"));
    }

    [Fact]
    public void The_category_without_a_name_survives_the_address()
        => Assert.Equal(EvidenceCategories.None, EvidenceStock.CategoryOf(EvidenceStock.CategoryKey(EvidenceCategories.None)));

    [Fact]
    public void The_stock_sentence_counts_what_is_there()
    {
        Assert.Equal("Die Kammer ist leer.", EvidenceStock.Sentence([Item("a", 0)]));
        Assert.StartsWith("5 Stück in 2 Sorten", EvidenceStock.Sentence([Item("a", 2), Item("b", 3), Item("c", 0)]), StringComparison.Ordinal);
    }

    [Fact]
    public void The_ledger_searches_items_and_keeps_the_newest_first()
    {
        var old = Entry("1", EvidenceEntryType.Deposit, At.AddDays(-2), ("Pistole", 2));
        var fresh = Entry("2", EvidenceEntryType.Withdrawal, At, ("Messer", 1), ("Funkgerät", 3));

        Assert.Equal(["2", "1"], EvidenceLedger.Ordered([old, fresh], "neu").Select(r => r.Entry.Id));
        Assert.True(EvidenceLedger.Matches(fresh, new(), "funk"));
        Assert.False(EvidenceLedger.Matches(fresh, new(EvidenceEntryType.Deposit), null));
        Assert.Equal("Messer und 1 weitere", EvidenceLedger.What(fresh));
        Assert.Equal("4 Stück in 2 Positionen, herausgegeben an FIB.", EvidenceRecords.Sentence(fresh));
    }

    [Fact]
    public void The_moves_of_an_item_count_only_its_own_positions()
    {
        var entry = Entry("1", EvidenceEntryType.Withdrawal, At, ("Messer", 1), ("Funkgerät", 3));

        Assert.Equal("3 herausgenommen", Assert.Single(EvidenceRecords.Moves([entry], "Funkgerät")).Title);
        Assert.EndsWith("Zuletzt ging etwas an FIB.", EvidenceRecords.Sentence(Item("Funkgerät", 2), [entry]), StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_tab_gives_the_overview()
    {
        var links = EvidenceRoomSections.ForEntry("e");

        Assert.Equal(OrgSections.Overview, EvidenceRoomSections.Find(links, "gibt-es-nicht").Slug);
        Assert.Equal(OrgSections.Overview, EvidenceRoomSections.Find(links, OrgSections.List).Slug);
        Assert.Equal(EvidenceRoomSections.Notes, EvidenceRoomSections.Find(links, "kommentare").Slug);
    }

    [Fact]
    public void Waiting_warrants_stand_first_and_the_sentence_names_the_viewers_share()
    {
        var rows = new[] { Signable("1", WarrantState.Valid), Signable("2", WarrantState.Requested, maySign: true), Signable("3", WarrantState.Requested) };

        // the two waiting ones share their date, so only the last place is fixed
        var order = WarrantListRules.Ordered(rows, WarrantListRules.DefaultOrder).Select(r => r.Warrant.Id).ToList();
        Assert.Equal("1", order[^1]);
        Assert.Equal("2 Anordnungen warten auf eine Unterschrift. Eine davon darfst du unterzeichnen.", WarrantListRules.Sentence(rows));
        Assert.True(WarrantListRules.View(rows[1], true).StatusUrgent);
        Assert.False(WarrantListRules.View(rows[2], true).StatusUrgent);
        Assert.Equal("Wartet auf Unterschrift", WarrantListRules.View(rows[2], true).Group);
        Assert.Null(WarrantListRules.View(rows[2], false).Group);
    }

    [Fact]
    public void A_partner_gets_neither_the_list_nor_the_links()
    {
        var own = WarrantSections.For(Signable("1", WarrantState.Requested, investigation: "i").Warrant, partner: true);

        Assert.DoesNotContain(own, l => l.Slug == WarrantSections.Links);
        Assert.Equal("/ermittlungen/i", own.Single(l => l.Slug == OrgSections.List).Href);
        Assert.Equal(WarrantSections.ListAddress,
            WarrantSections.For(Signable("2", WarrantState.Valid).Warrant, partner: false).Single(l => l.Slug == OrgSections.List).Href);
        Assert.Null(WarrantRecord.Facts(Signable("1", WarrantState.Requested), partner: true)[1].Href);
    }
}
