using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Tests.Services;

/// <summary>What the Administration start counts as open and as urgent.</summary>
public class AdministrationOverviewTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_start_is_the_overview_and_the_chat_has_its_own_address()
    {
        Assert.Equal("Übersicht", AdministrationSections.BySlug(null)!.Label);
        Assert.Equal(AdministrationChatRules.Href, AdministrationSections.Route(AdministrationChatRules.Slug));
    }

    [Fact]
    public void Every_card_links_to_a_section()
    {
        var cards = new[]
        {
            AdministrationOverview.Chat(new AdministrationChatState(Now, 2)),
            AdministrationOverview.SecurityChecks([]),
            AdministrationOverview.Evaluations([]),
            AdministrationOverview.Promotions([]),
            AdministrationOverview.Transfers([]),
            AdministrationOverview.Decorations([]),
            AdministrationOverview.Proceedings([]),
            AdministrationOverview.Parliament([]),
            AdministrationOverview.DepartmentPending([]),
        };
        Assert.All(cards, c => Assert.NotNull(AdministrationSections.BySlug(c.Slug)));
    }

    [Fact]
    public void Only_running_checks_count()
    {
        var card = AdministrationOverview.SecurityChecks(
        [
            new("1", "A", "Eins", BewerbungStatus.InSicherheitspruefung, null, Now, null, null),
            new("2", "B", "Zwei", BewerbungStatus.InSicherheitspruefung, true, Now, Now, null),
            new("3", "C", "Drei", BewerbungStatus.InSicherheitspruefung, false, Now, Now, null),
        ]);
        Assert.Equal(1, card.Open);
    }

    [Fact]
    public void Evaluations_count_each_agent_once_and_negative_ones_are_urgent()
    {
        var card = AdministrationOverview.Evaluations(
        [
            new("a", "Eins", Rank.SpecialAgent, null, null, Stale: true, Negative: false),
            new("b", "Zwei", Rank.SpecialAgent, Now, EvaluationGrade.Poor, Stale: true, Negative: true),
            new("c", "Drei", Rank.SpecialAgent, Now, EvaluationGrade.Good, Stale: false, Negative: false),
        ]);
        Assert.Equal(2, card.Open);
        Assert.Equal(1, card.Urgent);
        Assert.Equal("2 überfällig · 1 negativ", card.Note);
    }

    [Fact]
    public void Decided_transfers_and_closed_proceedings_are_not_open()
    {
        var transfers = AdministrationOverview.Transfers(
        [
            Transfer(TransferRequestStatus.Open),
            Transfer(TransferRequestStatus.Heard),
            Transfer(TransferRequestStatus.Granted),
            Transfer(TransferRequestStatus.Withdrawn),
        ]);
        Assert.Equal(2, transfers.Open);
        Assert.Equal(1, transfers.Urgent);

        var proceedings = AdministrationOverview.Proceedings(
        [
            Proceeding(DisciplinaryStatus.Open, suspended: true),
            Proceeding(DisciplinaryStatus.Suspended, suspended: false),
            Proceeding(DisciplinaryStatus.Decided, suspended: true),
        ]);
        Assert.Equal(2, proceedings.Open);
        Assert.Equal(1, proceedings.Urgent);
    }

    [Fact]
    public void Overdue_inquiries_are_urgent_and_answered_ones_drop_out()
    {
        var card = AdministrationOverview.Parliament(
        [
            Inquiry(ParliamentaryInquiryStatus.Received, overdue: true),
            Inquiry(ParliamentaryInquiryStatus.InProgress, overdue: false),
            Inquiry(ParliamentaryInquiryStatus.Answered, overdue: true),
        ]);
        Assert.Equal(2, card.Open);
        Assert.Equal(1, card.Urgent);
        Assert.Equal("1 über der Frist", card.Note);
    }

    [Fact]
    public void Nothing_open_has_no_note()
    {
        Assert.Null(AdministrationOverview.Chat(AdministrationChatState.None).Note);
        Assert.Null(AdministrationOverview.Decorations([]).Note);
    }

    private static TransferRow Transfer(TransferRequestStatus status)
        => new(Guid.NewGuid().ToString(), "a", "Eins", Division.Id, Division.Hrt, "Wunsch", status, null, Now,
            null, null, null, null, null, null, null);

    private static DisciplinaryRow Proceeding(DisciplinaryStatus status, bool suspended)
        => new(Guid.NewGuid().ToString(), "FIB-D-2026-0001", "a", "Eins", status, false, suspended, Now, null, null);

    private static ParliamentRow Inquiry(ParliamentaryInquiryStatus status, bool overdue)
        => new(Guid.NewGuid().ToString(), "FIB-PA-2026-0001", "Frage", status, Now, Now.AddDays(3), null, null, null, overdue);
}
