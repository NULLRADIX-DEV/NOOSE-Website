using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>Filter of the ticket desk.</summary>
public sealed record TicketFilter(TicketArt? Kind = null, TicketKategorie? Category = null, bool Mine = false);

/// <summary>One ticket as the desk or as someone attached to it gets it.</summary>
/// <param name="Desk">Null on the list of who is only attached.</param>
public sealed record TicketLine(string Id, string CaseNumber, string Subject, TicketStatus Status, TicketArt Kind, DateTime LastActivityAt, int Unread, TicketRow? Desk)
{
    public static TicketLine Of(TicketRow row)
        => new(row.Id, row.CaseNumber, row.Subject, row.Status, row.Kind, row.LastActivityAt, row.UnreadCount, row);

    public static TicketLine Of(TicketParticipationRow row)
        => new(row.Id, row.CaseNumber, row.Subject, row.Status, row.Kind, row.LastActivityAt, row.UnreadInternal, null);
}

/// <summary>Rows of the ticket pages, what waits for the house first.</summary>
public static class TicketRows
{
    public const string ByWaiting = "wartet";
    public const string ByPriority = "prioritaet";
    public const string ByActivity = "neu";

    /// <summary>A name longer than this is cut on the row.</summary>
    private const int NameLimit = 90;

    /// <summary>The desk scopes a page needs; the first page shows everything still running.</summary>
    public static IReadOnlyList<TicketInboxScope> Scopes(string tab) => tab switch
    {
        TicketTabs.Open => [TicketInboxScope.Offen],
        TicketTabs.Working => [TicketInboxScope.Bearbeitung],
        TicketTabs.Citizen => [TicketInboxScope.Wartet],
        TicketTabs.Closed => [TicketInboxScope.Geschlossen],
        TicketTabs.Attached => [],
        _ => [TicketInboxScope.Offen, TicketInboxScope.Bearbeitung, TicketInboxScope.Wartet],
    };

    public static string Question(string tab) => tab switch
    {
        TicketTabs.Open => "Was hat noch niemand angefasst?",
        TicketTabs.Working => "Was ist in Arbeit?",
        TicketTabs.Citizen => "Auf wen warten wir?",
        TicketTabs.Closed => "Was ist erledigt?",
        TicketTabs.Attached => "Woran bist du beteiligt?",
        _ => "Wer braucht eine Antwort?",
    };

    /// <summary>One sentence about the page, from its rows.</summary>
    public static string Sentence(string tab, IReadOnlyList<TicketLine> rows, DateTime nowUtc)
    {
        var n = rows.Count;
        switch (tab)
        {
            case TicketTabs.Attached:
                var unread = rows.Count(r => r.Unread > 0);
                return n == 0 ? "Du bist an keinem Ticket beteiligt."
                    : unread == 0 ? $"{NumberWords.Start(NumberWords.Count(n, "ein Ticket", "Tickets"))}, nichts Neues."
                    : $"In {(unread == 1 ? "einem" : NumberWords.Of(unread))} von {NumberWords.Of(n)} steht etwas Neues.";
            case TicketTabs.Closed:
                return n == 0 ? "Noch wurde nichts abgeschlossen." : "Auf ein geschlossenes Ticket kann der Bürger nicht mehr antworten.";
            default:
                var waiting = rows.Where(r => r.Desk?.WaitingSince is not null).ToList();
                if (waiting.Count == 0)
                {
                    return n == 0 ? "Hier liegt nichts." : "Niemand wartet gerade auf eine Antwort von uns.";
                }
                var longest = waiting.MinBy(r => r.Desk!.WaitingSince)!;
                var since = Waited(longest.Desk!.WaitingSince!.Value, nowUtc);
                return waiting.Count == 1 ? $"{longest.Desk.CitizenName} wartet seit {since}."
                    : $"{NumberWords.Start(NumberWords.Of(waiting.Count))} warten auf uns, am längsten {longest.Desk.CitizenName}, seit {since}.";
        }
    }

    public static IReadOnlyList<ListPreset> Orders(string tab)
        => tab == TicketTabs.Attached ? [new(ByActivity, "Neueste Aktivität")]
            : [new(ByWaiting, "Wer am längsten wartet"), new(ByPriority, "Nach Priorität"), new(ByActivity, "Neueste Aktivität")];

    public static IReadOnlyList<FilterPreset<TicketFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("extern", "Von Bürgern", new(TicketArt.Fuehrungsebene)),
        new("intern", "Aus dem Haus", new(TicketArt.Intern)),
    ];

    /// <summary>The value of <c>?art=</c>, as old links carry it.</summary>
    public static string? Art(TicketArt? kind) => kind switch { TicketArt.Fuehrungsebene => "extern", TicketArt.Intern => "intern", _ => null };

    public static TicketArt? Kind(string? art) => art switch { "extern" => TicketArt.Fuehrungsebene, "intern" => TicketArt.Intern, _ => null };

    public static IReadOnlyList<TicketLine> Ordered(IEnumerable<TicketLine> rows, string order) => (order switch
    {
        ByPriority => rows.OrderByDescending(r => r.Desk?.Priority ?? 0),
        ByActivity => rows.OrderBy(r => 0),
        _ => rows.OrderBy(r => Turn(r)).ThenBy(r => r.Desk?.WaitingSince ?? DateTime.MaxValue),
    }).ThenByDescending(r => r.LastActivityAt).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();

    // whose move it is
    private static int Turn(TicketLine row)
        => row.Status == TicketStatus.Geschlossen ? 4 : row.Desk?.AwaitingAnswer == true ? 0 : row.Status switch
        {
            TicketStatus.Offen => 1,
            TicketStatus.InBearbeitung => 2,
            _ => 3,
        };

    private static string TurnWords(TicketLine row) => Turn(row) switch
    {
        0 => "Wartet auf uns",
        1 => "Noch niemand dran",
        2 => "Wir sind dran",
        3 => "Der Bürger ist dran",
        _ => "Erledigt",
    };

    public static RowView View(TicketLine row, string order, DateTime nowUtc)
    {
        var name = PageText.Cut(row.Subject, NameLimit);
        var facts = new List<(string Label, string Value)>();
        if (row.Desk is not { } desk)
        {
            var plain = row.Kind == TicketArt.Intern ? "Aus dem Haus" : "Von einem Bürger";
            return new RowView(row.Id, $"/tickets/{row.Id}", name, Fresh(row.Unread), $"{row.CaseNumber}, {plain}", null, TicketStatusDisplay.Name(row.Status), false, null,
                Picture(row, nowUtc), new PreviewView($"{ListWording.Day(row.LastActivityAt, nowUtc)} tat sich zuletzt etwas.", News(row.Unread), facts));
        }
        // a closed ticket waits for nobody
        var waits = TicketRules.IsOpen(desk.Status) ? desk.WaitingSince : null;
        var reaction = TicketRules.Reaction(desk.Status, waits, nowUtc);
        var status = reaction == TicketReaction.Keine ? TicketStatusDisplay.Name(desk.Status)
            : $"Wartet seit {Waited(waits!.Value, nowUtc)}";
        facts.Add(("Bearbeiter", string.IsNullOrWhiteSpace(desk.HandlerCodename) ? "noch niemand" : desk.HandlerCodename));
        facts.Add(("Priorität", desk.PriorityIsManual ? $"{desk.Priority}, von Hand" : $"{desk.Priority}, automatisch"));
        facts.Add(("Zuletzt", MonthWords.Moment(desk.LastActivityAt)));
        var from = desk.Kind == TicketArt.Intern ? $"{desk.CitizenName} aus dem Haus" : desk.CitizenName;
        var summary = waits is { } since ? $"{desk.CitizenName} wartet seit {Waited(since, nowUtc)} auf eine Antwort."
            : desk.Status == TicketStatus.Geschlossen ? $"Geschlossen. {ListWording.Day(desk.LastActivityAt, nowUtc)} tat sich zuletzt etwas."
            : $"{from}, {TicketStatusDisplay.Name(desk.Status)}.";
        return new RowView(row.Id, $"/tickets/{row.Id}", name, Fresh(row.Unread), $"{from}, {TicketKategorieDisplay.Name(desk.Category)}, {desk.CaseNumber}", null, status,
            reaction is TicketReaction.Faellig or TicketReaction.Ueberfaellig, order == ByWaiting ? TurnWords(row) : null, Picture(row, nowUtc),
            new PreviewView(summary, News(row.Unread), facts));
    }

    /// <summary>The glass runs out while someone waits; else what kind of talk it is.</summary>
    public static Scene Picture(TicketLine row, DateTime nowUtc)
        => row.Desk?.WaitingSince is { } since && TicketRules.IsOpen(row.Status) ? LeadScenes.Glass(nowUtc - since)
            : row.Status == TicketStatus.Geschlossen ? Scenes.Scenes.Figure("haken")
            : row.Status == TicketStatus.WartetAufBuerger ? Scenes.Scenes.Figure("umschlag")
            : Scenes.Scenes.Figure("schrift");

    // phones have no preview
    private static string? Fresh(int unread) => unread == 0 ? null : $"{unread} neu";

    private static string? News(int unread) => unread == 0 ? null : unread == 1 ? "Eine neue Nachricht." : $"{NumberWords.Start(NumberWords.Of(unread))} neue Nachrichten.";

    /// <summary>Coarse age in words, "drei Stunden" or "zwei Tagen".</summary>
    public static string Waited(DateTime sinceUtc, DateTime nowUtc)
    {
        var waited = nowUtc - sinceUtc;
        var minutes = Math.Max(1, (int)waited.TotalMinutes);
        return waited < TimeSpan.FromHours(1) ? (minutes == 1 ? "einer Minute" : $"{NumberWords.Of(minutes)} Minuten")
            : waited < TimeSpan.FromDays(1) ? ((int)waited.TotalHours == 1 ? "einer Stunde" : $"{NumberWords.Of((int)waited.TotalHours)} Stunden")
            : (int)waited.TotalDays == 1 ? "einem Tag" : $"{NumberWords.Of((int)waited.TotalDays)} Tagen";
    }
}
