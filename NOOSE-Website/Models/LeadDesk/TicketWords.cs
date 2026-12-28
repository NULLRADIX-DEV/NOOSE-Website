using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>What a viewer may do on a ticket; the service decides again.</summary>
/// <param name="Handle">The desk: status, handler, order, participants, deletion and the answer to the citizen.</param>
/// <param name="Note">Internal notes: the desk and everyone attached.</param>
public sealed record TicketRights(bool Handle, bool Note)
{
    public static TicketRights Of(ClaimsPrincipal user) => new(user.MayWrite() && user.IsLeadership(), user.MayWrite());
}

/// <summary>The one thing due on a ticket.</summary>
public enum TicketStep
{
    None,
    Take,
    Close,
    Reopen,
}

/// <summary>A ticket in words: who waits, who reads what, what is next.</summary>
public static class TicketWords
{
    public static bool Internal(TicketDetail ticket) => ticket.Kind == TicketArt.Intern;

    /// <summary>Where the ticket stands.</summary>
    /// <param name="waitingSince">Newest line of the citizen while nobody answered it.</param>
    public static string Standing(TicketDetail ticket, DateTime? waitingSince, DateTime nowUtc)
    {
        if (ticket.Status == TicketStatus.Geschlossen)
        {
            var by = ticket.ClosedByCodename is { Length: > 0 } name ? $" von {name}" : string.Empty;
            return ticket.ClosedAt is { } at ? $"Abgeschlossen {Inside(ListWording.Day(at, nowUtc))}{by}." : "Abgeschlossen.";
        }
        if (waitingSince is { } since && !Internal(ticket))
        {
            return $"{ticket.CitizenName} wartet seit {TicketRows.Waited(since, nowUtc)} auf eine Antwort.";
        }
        return ticket.Status switch
        {
            TicketStatus.Offen => "Noch niemand kümmert sich darum.",
            TicketStatus.WartetAufBuerger => "Beantwortet, jetzt ist der Bürger dran.",
            _ => string.IsNullOrWhiteSpace(ticket.HandlerCodename) ? "In Bearbeitung." : $"{ticket.HandlerCodename} kümmert sich darum.",
        };
    }

    // a day inside a sentence
    private static string Inside(string day) => char.ToLowerInvariant(day[0]) + day[1..];

    /// <summary>Since when the citizen waits, read from the thread.</summary>
    public static DateTime? WaitingSince(IReadOnlyList<TicketMessageRow> citizenThread)
        => citizenThread.Count > 0 && citizenThread[^1].FromCitizen ? citizenThread[^1].CreatedAt : null;

    /// <param name="attached">Codenames of who is attached.</param>
    public static IReadOnlyList<FactView> Facts(TicketDetail ticket, IReadOnlyList<string> attached) => new (string Label, string? Value, bool Urgent)[]
        {
            (Internal(ticket) ? "Eröffnet von" : "Bürger", Internal(ticket) ? ticket.OpenedByCodename ?? "Unbekannt" : ticket.CitizenName, false),
            ("Konto", !Internal(ticket) && ticket.CitizenIsBlocked ? "Gesperrt" : null, true),
            ("Bearbeiter", string.IsNullOrWhiteSpace(ticket.HandlerCodename) ? "Noch niemand" : ticket.HandlerCodename, false),
            ("Kategorie", TicketKategorieDisplay.Name(ticket.Category), false),
            // only the hand-set order lives on the ticket
            ("Priorität", ticket.PriorityOverride is { } fixedOrder ? $"{fixedOrder}, von Hand" : null, false),
            ("Eröffnet", MonthWords.Moment(ticket.CreatedAt), false),
            ("Zuletzt", MonthWords.Moment(ticket.LastActivityAt), false),
            ("Beteiligt", attached.Count == 0 ? null : attached.Count > 4 ? $"{string.Join(", ", attached.Take(3))} und {NumberWords.Of(attached.Count - 3)} weitere" : NumberWords.Join(attached), false),
        }
        .Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => new FactView(f.Label, f.Value, f.Urgent)).ToList();

    /// <summary>Why it was closed; stays in the house.</summary>
    public static string? Closure(TicketDetail ticket)
        => ticket.ClosingReason is not { } reason ? null
            : $"Grund: {TicketAbschlussgrundDisplay.Name(reason)}.{(string.IsNullOrWhiteSpace(ticket.ClosingNote) ? string.Empty : $" {ticket.ClosingNote.Trim()}")}";

    public static TicketStep NextStep(TicketDetail ticket, TicketRights rights)
        => !rights.Handle ? TicketStep.None
            : !TicketRules.IsOpen(ticket.Status) ? TicketStep.Reopen
            : ticket.HandlerId is null ? TicketStep.Take : TicketStep.Close;

    /// <summary>Status moves beside the main action.</summary>
    public static IEnumerable<TicketStatus> OtherMoves(TicketDetail ticket, TicketRights rights)
        => TicketRules.AllowedTargets(ticket.Status).Where(t => NextStep(ticket, rights) switch
        {
            TicketStep.Close => t != TicketStatus.Geschlossen,
            TicketStep.Reopen => t != TicketStatus.InBearbeitung,
            _ => true,
        });

    /// <summary>The words of a status move in the menu.</summary>
    public static string Move(TicketStatus target) => target switch
    {
        TicketStatus.InBearbeitung => "Wieder in Bearbeitung nehmen",
        TicketStatus.WartetAufBuerger => "Auf den Bürger warten",
        TicketStatus.Geschlossen => "Abschließen",
        _ => $"Auf „{TicketStatusDisplay.Name(target)}“ setzen",
    };

    /// <summary>Who reads what is typed here; stands at the field.</summary>
    public static (string Mark, string Text) Reader(TicketMessageAudience audience, string? citizen)
        => audience == TicketMessageAudience.Intern
            ? ("Bleibt im Haus", "Das lesen nur die Führungsebene, die Administration, der Bearbeiter und die Beteiligten.")
            : ("Geht nach draußen", $"Das liest {(string.IsNullOrWhiteSpace(citizen) ? "der Bürger" : citizen)}. Als Absender steht „{TicketRules.AgencySender}“, nie dein Codename.");
}
