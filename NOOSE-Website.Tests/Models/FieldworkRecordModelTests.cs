using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.TipDesk;
using NOOSE_Website.Models.WantedDesk;

namespace NOOSE_Website.Tests.Models;

/// <summary>The pure rules of the wanted desk, the tip trays and the abductions.</summary>
public sealed class FieldworkRecordModelTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);

    private static WantedRow Wanted(string name, bool wanted, int? score, LifeStatus life = LifeStatus.Alive)
        => new(name, $"FIB-P-{name}", name, ["Schatten"], Classification.Unknown, life, score, null,
            DocumentClassification.None, wanted, null);

    private static TipRow Tip(string id, int priority, bool waits = false, string? group = null, TipKind kind = TipKind.Beobachtung)
        => new(id, $"HW-{id}", TipStatus.Neu, Now, "Text", true, null, null, null, false, null, null, waits, priority, 1, group,
            group is null ? 0 : 2, kind, null);

    [Fact]
    public void A_partner_gets_the_board_instead_of_an_internal_page()
    {
        Assert.Equal(WantedPages.Board, WantedPages.Known("einsprueche", internalAgent: false));
        Assert.Equal("einsprueche", WantedPages.Known("einsprueche", internalAgent: true));
        Assert.DoesNotContain(WantedPages.Pages(WantedPages.Board, internalAgent: false), p => p.Href.Contains("oeffentlich"));
    }

    [Fact]
    public void Who_is_listed_by_hand_stands_first()
    {
        var rows = WantedBoardRules.Ordered([Wanted("A", false, 90), Wanted("B", true, 10)], WantedBoardRules.DefaultOrder);

        Assert.Equal(["B", "A"], rows.Select(r => r.Name));
    }

    [Fact]
    public void The_board_search_reads_aliases()
    {
        Assert.True(WantedBoardRules.Matches(Wanted("A", false, 90), new(), "schatten"));
        Assert.False(WantedBoardRules.Matches(Wanted("A", false, 90), new(WantedBoardRules.Fugitive), null));
    }

    [Fact]
    public void A_tip_that_waits_stands_first_and_a_group_shows_once()
    {
        var rows = TipListRules.Shown([Tip("1", 50, group: "g"), Tip("2", 40, group: "g"), Tip("3", 5, waits: true)],
            new TipFilter(Collapsed: true), TipListRules.DefaultOrder);

        Assert.Equal(["3", "1"], rows.Select(r => r.Id));
    }

    [Fact]
    public void Only_captures_leaves_the_observations_out()
    {
        var rows = TipListRules.Shown([Tip("1", 5), Tip("2", 5, kind: TipKind.Ergreifung)], new TipFilter(Captures: true), "neu");

        Assert.Equal("2", Assert.Single(rows).Id);
    }

    [Theory]
    [InlineData(6, AbductionOutcome.Rescued, "6 Stunden")]
    [InlineData(1, AbductionOutcome.Rescued, "1 Stunde")]
    [InlineData(96, AbductionOutcome.Released, "4 Tage")]
    public void An_abduction_lasts_from_the_grab_to_the_release(int hours, AbductionOutcome outcome, string words)
        => Assert.Equal(words, AbductionRules.Duration(
            new AgentAbduction { Timestamp = Now.AddHours(-hours), ReleasedAt = Now, Outcome = outcome }, Now));

    [Fact]
    public void Who_is_still_held_counts_up_to_now()
        => Assert.Equal("seit 3 Tagen", AbductionRules.Duration(
            new AgentAbduction { Timestamp = Now.AddDays(-3), Outcome = AbductionOutcome.StillHeld }, Now));

    [Fact]
    public void A_compromise_list_shows_the_open_ones_until_asked()
    {
        var cleared = new CompromisedRecord("c", "a", "ENT-1", "Person", "p", "Wer", null, CompromiseStatus.Cleared, null, Now);

        Assert.False(AbductionRules.Matches(cleared, new CompromiseFilter(), null));
        Assert.True(AbductionRules.Matches(cleared, new CompromiseFilter(true), "ent-1"));
    }
}
