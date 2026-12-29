using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Public;

/// <summary>The matter that moved last in a citizen's own area.</summary>
public sealed record CitizenMatter(string Title, string Sub, string Href, DateTime At, bool Waiting);

/// <summary>A citizen's own matters as rows and sentences; made of the outward records only.</summary>
public static class CitizenRows
{
    public const string Unreadable = "Gerade nicht lesbar";

    private static string Day(DateTime utc) => PublicRows.Day(utc);

    /// <summary>What a tip is called: the person it is about, else its day.</summary>
    public static string TipTitle(TipKind kind, string? wanted, DateTime createdAt)
    {
        var word = kind == TipKind.Ergreifung ? TipKindDisplay.Name(kind) : "Hinweis";
        return string.IsNullOrWhiteSpace(wanted) ? $"{word} vom {Day(createdAt)}" : $"{word} zu {wanted}";
    }

    public static EntryView Tip(CitizenTipRow row)
        => new(TipTitle(row.Kind, row.WantedDisplayName, row.CreatedAt), News(row.UnreadCount) ?? TipStatusDisplay.CitizenName(row.Status),
            $"{row.CaseNumber}, {Day(row.CreatedAt)}", row.Excerpt, $"/buerger/hinweise/{row.CaseNumber}",
            Waits(row), Scenes.Scenes.Figure("auge"));

    public static EntryView Ticket(CitizenTicketRow row)
        => new(row.Subject, News(row.UnreadCount) ?? TicketStatusDisplay.CitizenName(row.Status),
            $"{row.CaseNumber}, zuletzt am {MonthWords.Moment(row.LastActivityAt)}", Href: $"/buerger/tickets/{row.CaseNumber}",
            Urgent: Waits(row), Scene: Scenes.Scenes.Figure("umschlag"));

    /// <summary>"Neue Nachricht", or null while everything was read.</summary>
    public static string? News(int unread) => unread switch
    {
        <= 0 => null,
        1 => "Neue Nachricht",
        _ => $"{unread} neue Nachrichten",
    };

    /// <summary>The overview line of one kind of matter; null rows could not be read.</summary>
    public static EntryView Tips(IReadOnlyList<CitizenTipRow>? rows)
        => Area("Meine Hinweise", "/buerger/hinweise", "auge", rows, r => r.UnreadCount, r => r.Status == TipStatus.Rueckfrage,
            r => $"Zuletzt {TipTitle(r.Kind, r.WantedDisplayName, r.CreatedAt)}: {TipStatusDisplay.CitizenName(r.Status)}", "Sie haben noch keinen gegeben.");

    public static EntryView Tickets(IReadOnlyList<CitizenTicketRow>? rows)
        => Area("Meine Tickets", "/buerger/tickets", "umschlag", rows, r => r.UnreadCount, r => r.Status == TicketStatus.WartetAufBuerger,
            r => $"Zuletzt „{r.Subject}“: {TicketStatusDisplay.CitizenName(r.Status)}", "Fragen und Anliegen an die Führungsebene.");

    public static EntryView Objections(IReadOnlyList<CitizenObjectionRow>? rows)
        => Area("Einspruch", "/buerger/einspruch", "unterschrift", rows, _ => 0, _ => false,
            r => $"Gegen {r.WantedDisplayName}: {ObjectionStatusDisplay.CitizenName(r.Status)}", "Falls zu Unrecht nach Ihnen gesucht wird.");

    /// <summary>The matter that moved last; unread and waiting ones come first.</summary>
    public static CitizenMatter? Newest(IReadOnlyList<CitizenTipRow>? tips, IReadOnlyList<CitizenTicketRow>? tickets, IReadOnlyList<CitizenObjectionRow>? objections)
    {
        var all = new List<CitizenMatter>();
        all.AddRange((tips ?? []).Select(r => new CitizenMatter(TipTitle(r.Kind, r.WantedDisplayName, r.CreatedAt),
            News(r.UnreadCount) ?? TipStatusDisplay.CitizenName(r.Status), $"/buerger/hinweise/{r.CaseNumber}", r.CreatedAt, Waits(r))));
        all.AddRange((tickets ?? []).Select(r => new CitizenMatter(r.Subject,
            News(r.UnreadCount) ?? TicketStatusDisplay.CitizenName(r.Status), $"/buerger/tickets/{r.CaseNumber}", r.LastActivityAt, Waits(r))));
        all.AddRange((objections ?? []).Select(r => new CitizenMatter($"Einspruch gegen {r.WantedDisplayName}",
            ObjectionStatusDisplay.CitizenName(r.Status), "/buerger/einspruch", r.DecidedAt ?? r.CreatedAt, false)));
        return all.OrderByDescending(m => m.Waiting).ThenByDescending(m => m.At).FirstOrDefault();
    }

    private static bool Waits(CitizenTipRow row) => row.UnreadCount > 0 || row.Status == TipStatus.Rueckfrage;

    private static bool Waits(CitizenTicketRow row) => row.UnreadCount > 0 || row.Status == TicketStatus.WartetAufBuerger;

    // the services hand out the newest first
    private static EntryView Area<T>(string name, string href, string figure, IReadOnlyList<T>? rows, Func<T, int> unread,
        Func<T, bool> asks, Func<T, string> newest, string none)
    {
        var scene = Scenes.Scenes.Figure(figure);
        if (rows is null)
        {
            return new(name, Unreadable, "Bitte laden Sie die Seite neu.", Href: href, Scene: scene);
        }
        if (rows.Count == 0)
        {
            return new(name, null, none, Href: href, Scene: scene);
        }
        var news = rows.Sum(unread);
        var waiting = rows.Count(asks);
        return new(name, news > 0 ? $"{news} neu" : waiting > 0 ? "Antwort erwartet" : $"{rows.Count}", newest(rows[0]), Href: href,
            Urgent: news > 0 || waiting > 0, Scene: scene);
    }
}
