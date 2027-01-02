using System.Security.Claims;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.LeadDesk;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Models;

/// <summary>The ticket desk in words: who waits for us, who reads what, what is due next.</summary>
public sealed class TicketDeskModelTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static TicketLine Line(string id, TicketStatus status, double? waitingHours = null, int priority = 5, TicketArt kind = TicketArt.Fuehrungsebene)
        => TicketLine.Of(new TicketRow(id, $"T-{id}", $"Anliegen {id}", status, kind, TicketKategorie.Auskunft, Now.AddDays(-3), Now.AddHours(-1),
            "Jonas Weber", null, waitingHours is not null, 0, waitingHours is { } h ? Now.AddHours(-h) : null, priority, false));

    private static TicketDetail Ticket(TicketStatus status, string? handler = null, TicketArt kind = TicketArt.Fuehrungsebene)
        => new("t1", "T-1", "Anliegen", status, kind, TicketKategorie.Auskunft, Now.AddDays(-3), Now.AddHours(-1), "Jonas Weber", false,
            handler, handler, kind == TicketArt.Intern ? "Luchs" : null, null, null, null, null, null);

    private static ClaimsPrincipal Leader => ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.SectionChief).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Administration => ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.SpecialAgent).AsDivision(Division.Id).AsHrb().Build();
    private static ClaimsPrincipal Agent => ClaimsPrincipalBuilder.Agent("neu").WithRank(Rank.SpecialAgent).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();
    private static ClaimsPrincipal Demo => ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsHrb().AsDemo().Build();

    [Fact]
    public void Only_leadership_answers_the_citizen_and_who_reads_along_writes_nothing()
    {
        Assert.Equal(new TicketRights(true, true), TicketRights.Of(Leader));
        Assert.Equal(new TicketRights(false, true), TicketRights.Of(Administration));
        Assert.Equal(new TicketRights(false, true), TicketRights.Of(Agent));
        Assert.Equal(new TicketRights(false, false), TicketRights.Of(Supervision));
        Assert.Equal(new TicketRights(false, false), TicketRights.Of(Demo));
    }

    [Fact]
    public void The_Administration_reads_the_desk_and_an_agent_only_the_own_list()
    {
        Assert.Equal(TicketTabs.Closed, AreaPages.Tickets.Known(TicketTabs.Closed, Administration));
        Assert.Equal(TicketTabs.Attached, AreaPages.Tickets.Known(TicketTabs.Closed, Agent));
    }

    [Fact]
    public void Who_waits_for_us_stands_first_the_longest_before_all()
    {
        var rows = new[]
        {
            Line("zu", TicketStatus.Geschlossen), Line("buerger", TicketStatus.WartetAufBuerger), Line("kurz", TicketStatus.InBearbeitung, 2),
            Line("neu", TicketStatus.Offen), Line("lang", TicketStatus.Offen, 30),
        };

        Assert.Equal(new[] { "lang", "kurz", "neu", "buerger", "zu" }, TicketRows.Ordered(rows, TicketRows.ByWaiting).Select(r => r.Id));
        Assert.StartsWith("Zwei warten auf uns, am längsten Jonas Weber", TicketRows.Sentence(TicketTabs.Waiting, rows, Now), StringComparison.Ordinal);
        Assert.Equal("Niemand wartet gerade auf eine Antwort von uns.", TicketRows.Sentence(TicketTabs.Waiting, [Line("neu", TicketStatus.Offen)], Now));
        Assert.Equal("Hier liegt nichts.", TicketRows.Sentence(TicketTabs.Open, [], Now));
    }

    [Fact]
    public void An_overdue_ticket_stands_out_and_the_glass_has_run_out()
    {
        var late = TicketRows.View(Line("lang", TicketStatus.Offen, 30), TicketRows.ByWaiting, Now);
        var fresh = TicketRows.View(Line("kurz", TicketStatus.Offen, 2), TicketRows.ByWaiting, Now);

        Assert.True(late.StatusUrgent);
        Assert.False(fresh.StatusUrgent);
        Assert.Contains("\"anteil\":100", late.Scene.ToAttribute(), StringComparison.Ordinal);
        Assert.Contains("\"anteil\":8", fresh.Scene.ToAttribute(), StringComparison.Ordinal);
        Assert.Equal("/tickets/lang", late.Href);
        Assert.Equal("Wartet auf uns", late.Group);
    }

    [Fact]
    public void A_closed_ticket_waits_for_nobody()
    {
        var view = TicketRows.View(Line("zu", TicketStatus.Geschlossen, 400), TicketRows.ByActivity, Now);

        Assert.StartsWith("Geschlossen. ", view.Preview.Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("wartet", view.Preview.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.False(view.StatusUrgent);
    }

    [Fact]
    public void Someone_only_attached_sees_neither_the_name_nor_the_order_of_the_desk()
    {
        var row = TicketLine.Of(new TicketParticipationRow("t1", "T-1", "Anliegen", TicketStatus.Offen, TicketArt.Fuehrungsebene, Now.AddHours(-2), 2));
        var view = TicketRows.View(row, TicketRows.ByActivity, Now);

        Assert.DoesNotContain("Weber", view.Place, StringComparison.Ordinal);
        Assert.Empty(view.Preview.Facts);
        Assert.Equal("Zwei neue Nachrichten.", view.Preview.Hint);
        Assert.Equal("2 neu", view.Side);
        Assert.Contains("etwas Neues", TicketRows.Sentence(TicketTabs.Attached, [row], Now), StringComparison.Ordinal);
    }

    [Fact]
    public void The_first_page_reads_everything_still_running()
    {
        Assert.Equal(new[] { TicketInboxScope.Offen, TicketInboxScope.Bearbeitung, TicketInboxScope.Wartet }, TicketRows.Scopes(TicketTabs.Waiting));
        Assert.Equal(TicketInboxScope.Geschlossen, Assert.Single(TicketRows.Scopes(TicketTabs.Closed)));
        Assert.Empty(TicketRows.Scopes(TicketTabs.Attached));
        Assert.Equal(TicketArt.Intern, TicketRows.Kind(TicketRows.Art(TicketArt.Intern)));
        Assert.Null(TicketRows.Kind("alles"));
    }

    [Fact]
    public void There_is_one_main_action_and_only_for_the_desk()
    {
        var desk = TicketRights.Of(Leader);

        Assert.Equal(TicketStep.Take, TicketWords.NextStep(Ticket(TicketStatus.Offen), desk));
        Assert.Equal(TicketStep.Close, TicketWords.NextStep(Ticket(TicketStatus.InBearbeitung, "Falke"), desk));
        Assert.Equal(TicketStep.Reopen, TicketWords.NextStep(Ticket(TicketStatus.Geschlossen, "Falke"), desk));
        Assert.Equal(TicketStep.None, TicketWords.NextStep(Ticket(TicketStatus.Offen), TicketRights.Of(Administration)));
        Assert.DoesNotContain(TicketStatus.Geschlossen, TicketWords.OtherMoves(Ticket(TicketStatus.InBearbeitung, "Falke"), desk));
        Assert.DoesNotContain(TicketStatus.InBearbeitung, TicketWords.OtherMoves(Ticket(TicketStatus.Geschlossen, "Falke"), desk));
        Assert.Contains(TicketStatus.Geschlossen, TicketWords.OtherMoves(Ticket(TicketStatus.Offen), desk));
    }

    [Fact]
    public void The_field_says_who_reads_along_before_anything_is_typed()
    {
        var outside = TicketWords.Reader(TicketMessageAudience.Buerger, "Jonas Weber");
        var inside = TicketWords.Reader(TicketMessageAudience.Intern, "Jonas Weber");

        Assert.Equal("Geht nach draußen", outside.Mark);
        Assert.Contains("Jonas Weber", outside.Text, StringComparison.Ordinal);
        Assert.Contains("Absender", outside.Text, StringComparison.Ordinal);
        Assert.Equal("Bleibt im Haus", inside.Mark);
        Assert.DoesNotContain("Jonas Weber", inside.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_facts_lead_to_the_files_of_the_agents()
    {
        var facts = TicketWords.Facts(Ticket(TicketStatus.InBearbeitung, "Falke"), [new NamedAgent("a1", "Luchs"), new NamedAgent("a2", "Wolf")]);

        Assert.Equal("Falke", Assert.Single(facts.Single(f => f.Label == "Bearbeiter").Agents).Name);
        Assert.Equal(["a1", "a2"], facts.Single(f => f.Label == "Beteiligt").Agents.Select(a => a.Id));
        // named in the head
        Assert.DoesNotContain(facts, f => f.Value == "Jonas Weber");
        var open = TicketWords.Facts(Ticket(TicketStatus.Offen), []);
        Assert.Equal("Noch niemand", open.Single(f => f.Label == "Bearbeiter").Value);
        Assert.DoesNotContain(open, f => f.Label == "Beteiligt");
    }

    [Fact]
    public void The_sentence_says_whose_turn_it_is()
    {
        Assert.StartsWith("Jonas Weber wartet seit", TicketWords.Standing(Ticket(TicketStatus.Offen), Now.AddHours(-7), Now), StringComparison.Ordinal);
        Assert.Equal("Noch niemand kümmert sich darum.", TicketWords.Standing(Ticket(TicketStatus.Offen), null, Now));
        Assert.Equal("Falke kümmert sich darum.", TicketWords.Standing(Ticket(TicketStatus.InBearbeitung, "Falke"), null, Now));
        Assert.DoesNotContain("wartet seit", TicketWords.Standing(Ticket(TicketStatus.Offen, kind: TicketArt.Intern), Now.AddHours(-7), Now), StringComparison.Ordinal);
    }

    [Fact]
    public void The_citizen_waits_only_while_the_last_line_is_theirs()
    {
        TicketMessageRow Message(string id, bool citizen, int hoursAgo)
            => new(id, TicketMessageAudience.Buerger, "Text", citizen, null, Now.AddHours(-hoursAgo), null, false, false, null);

        Assert.Equal(Now.AddHours(-1), TicketWords.WaitingSince([Message("a", false, 5), Message("b", true, 1)]));
        Assert.Null(TicketWords.WaitingSince([Message("a", true, 5), Message("b", false, 1)]));
        Assert.Null(TicketWords.WaitingSince([]));
    }

    [Theory]
    [InlineData(0.5, "30 Minuten")]
    [InlineData(1.5, "einer Stunde")]
    [InlineData(7, "sieben Stunden")]
    [InlineData(30, "einem Tag")]
    [InlineData(75, "drei Tagen")]
    public void The_waiting_time_is_told_roughly(double hours, string words)
        => Assert.Equal(words, TicketRows.Waited(Now.AddHours(-hours), Now));
}
