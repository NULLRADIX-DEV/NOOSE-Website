using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;

namespace NOOSE_Website.Tests.Models;

/// <summary>The rows and sentences of a citizen's own area.</summary>
public sealed class CitizenRowsTests
{
    private static readonly DateTime May = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private static CitizenTipRow Tip(string number = "H-1", TipStatus status = TipStatus.Neu, int unread = 0, string? wanted = null,
        DateTime? at = null, TipKind kind = TipKind.Beobachtung)
        => new(number, status, at ?? May, "Am Hafen", null, wanted, false, unread, kind, null);

    private static CitizenTicketRow Ticket(string number = "T-1", TicketStatus status = TicketStatus.Offen, int unread = 0, DateTime? at = null)
        => new(number, "Frage zum Ausweis", status, May, at ?? May, unread);

    private static CitizenObjectionRow Objection(DateTime? decided = null)
        => new("E-1", "FA-1", "Kai Sturm", decided is null ? ObjectionStatus.Neu : ObjectionStatus.Abgelehnt, "Grund", null, May, decided);

    [Fact]
    public void A_tip_is_called_after_the_person_else_after_its_day()
    {
        Assert.Equal("Hinweis zu Kai Sturm", CitizenRows.TipTitle(TipKind.Beobachtung, "Kai Sturm", May));
        Assert.Equal($"Hinweis vom {PublicRows.Day(May)}", CitizenRows.TipTitle(TipKind.Beobachtung, " ", May));
        Assert.Equal($"{TipKindDisplay.Name(TipKind.Ergreifung)} vom {PublicRows.Day(May)}", CitizenRows.TipTitle(TipKind.Ergreifung, null, May));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "Neue Nachricht")]
    [InlineData(3, "3 neue Nachrichten")]
    public void News_counts_the_unread_lines(int unread, string? words)
        => Assert.Equal(words, CitizenRows.News(unread));

    [Fact]
    public void A_row_tells_the_citizen_words_and_links_by_case_number()
    {
        var tip = CitizenRows.Tip(Tip(status: TipStatus.Verworfen));
        var ticket = CitizenRows.Ticket(Ticket(status: TicketStatus.WartetAufBuerger));

        Assert.Equal(TipStatusDisplay.CitizenName(TipStatus.Verworfen), tip.Meta);
        Assert.Equal("/buerger/hinweise/H-1", tip.Href);
        Assert.False(tip.Urgent);
        Assert.Equal(TicketStatusDisplay.CitizenName(TicketStatus.WartetAufBuerger), ticket.Meta);
        Assert.Equal("/buerger/tickets/T-1", ticket.Href);
        Assert.True(ticket.Urgent);
    }

    [Fact]
    public void An_area_tells_unread_from_waiting_from_quiet()
    {
        var unread = CitizenRows.Tips([Tip(unread: 2), Tip("H-2")]);
        var waiting = CitizenRows.Tips([Tip(status: TipStatus.Rueckfrage)]);
        var quiet = CitizenRows.Tickets([Ticket(), Ticket("T-2")]);

        Assert.Equal(("2 neu", true), (unread.Meta, unread.Urgent));
        Assert.Equal(("Antwort erwartet", true), (waiting.Meta, waiting.Urgent));
        Assert.Equal(("2", false), (quiet.Meta, quiet.Urgent));
    }

    [Fact]
    public void An_unreadable_area_never_reads_as_an_empty_one()
    {
        Assert.All(new[] { CitizenRows.Tips(null), CitizenRows.Tickets(null), CitizenRows.Objections(null) },
            row => Assert.Equal(CitizenRows.Unreadable, row.Meta));
        Assert.All(new[] { CitizenRows.Tips([]), CitizenRows.Tickets([]), CitizenRows.Objections([]) }, row => Assert.Null(row.Meta));
    }

    [Fact]
    public void The_newest_matter_puts_a_waiting_one_first()
    {
        var older = Tip(status: TipStatus.Rueckfrage, at: May.AddDays(-3));

        var newest = CitizenRows.Newest([older], [Ticket(at: May)], [Objection(May.AddDays(1))]);

        Assert.Equal("/buerger/hinweise/H-1", newest!.Href);
        Assert.True(newest.Waiting);
    }

    [Fact]
    public void Without_a_waiting_matter_the_latest_one_wins()
    {
        var newest = CitizenRows.Newest([Tip()], null, [Objection(May.AddDays(1))]);

        Assert.Equal("Einspruch gegen Kai Sturm", newest!.Title);
        Assert.Null(CitizenRows.Newest(null, [], null));
    }
}
