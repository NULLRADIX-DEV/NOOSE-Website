using System.Globalization;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Kasse;

/// <summary>What the cash pages say; amounts and balances only as the service gave them.</summary>
public static class CashWords
{
    /// <summary>Bookings before "Ältere Buchungen".</summary>
    public const int PageSize = 20;

    private const int TwoYears = 730;

    /// <summary>Points of the curve.</summary>
    public const int CurveLimit = 14;

    public static string Address(string id) => $"/kasse/buchung/{Uri.EscapeDataString(id)}";

    public static string NewAddress(KassenKonto account) => $"/kasse/buchung/neu?konto={(int)account}";

    public static string Tab(KassenKonto account) => account == KassenKonto.Schwarzgeld ? AreaPages.BlackCash : AreaPages.GreenCash;

    public static string Page(KassenKonto account) => AreaPages.Cash.Of(Tab(account));

    /// <summary>"Grüngeld, 24 Buchungen, die letzte gestern".</summary>
    public static string Stand(KassenKontoSummary summary, DateTime now)
    {
        var name = KassenKontoDisplay.Name(summary.Account);
        return summary.LastBookingAt is not { } last ? $"{name}, noch keine Buchung"
            : summary.Count == 1 ? $"{name}, eine Buchung {WhenWords.Lower(WhenWords.Day(MonthWords.Local(last), now))}"
            : $"{name}, {NumberWords.Digits(summary.Count)} Buchungen, die letzte {WhenWords.Lower(WhenWords.Day(MonthWords.Local(last), now))}";
    }

    /// <summary>"Bei Ausgaben wie in den letzten 30 Tagen reicht das Geld noch etwa 41 Tage, bis zum 7. Februar."</summary>
    public static string Lasts(CashOutlook outlook)
    {
        var within = $"in den letzten {NumberWords.Of(outlook.Days)} Tagen";
        if (outlook is { Fate: CashFate.RunsOut, DaysLeft: { } left, EmptyOn: { } day })
        {
            var pace = $"Bei {(outlook.Received > 0 ? "Einnahmen und Ausgaben" : "Ausgaben")} wie {within} reicht das Geld";
            return left switch
            {
                0 => $"{pace} keinen ganzen Tag mehr.",
                1 => $"{pace} noch etwa einen Tag, bis zum {Day(day)}.",
                > TwoYears => $"{pace} noch länger als zwei Jahre.",
                _ => $"{pace} noch etwa {NumberWords.Of(left)} Tage, bis zum {Day(day)}{(left > 300 ? $" {day.Year}" : string.Empty)}.",
            };
        }
        return outlook.Fate switch
        {
            CashFate.Empty => "Die Kasse ist leer.",
            CashFate.Idle => $"{NumberWords.Start(within)} wurde nichts ausgegeben, das Geld bleibt also liegen.",
            CashFate.Covered when outlook.Received == outlook.Spent => $"{NumberWords.Start(within)} kam genauso viel herein, wie hinausging.",
            CashFate.Covered => $"Es kommt mehr herein, als hinausgeht, gerechnet mit den letzten {NumberWords.Of(outlook.Days)} Tagen.",
            _ => "Wie lange das Geld reicht, lässt sich erst nach einer Woche mit Buchungen sagen.",
        };
    }

    private static string Day(DateOnly day) => day.ToString("d. MMMM", NumberWords.German);

    public static string Other(KassenKontoSummary summary) => $"Im {KassenKontoDisplay.Name(summary.Account)} liegen {Money.Format(summary.Balance)}.";

    /// <summary>Whoever booked into this ledger, by name.</summary>
    public static IReadOnlyList<(string Id, string Name)> Bookers(IReadOnlyList<KassenBuchungDisplay> ledger)
        => ledger.Where(r => !string.IsNullOrEmpty(r.Buchung.BookedById))
            .GroupBy(r => r.Buchung.BookedById!)
            .Select(g => (g.Key, g.First().BookedByCodename))
            .OrderBy(b => b.BookedByCodename, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>How many bookings a filter leaves.</summary>
    public static int Count(IReadOnlyList<KassenBuchungDisplay> ledger, string? booker)
        => booker is null ? ledger.Count : ledger.Count(r => r.Buchung.BookedById == booker);

    /// <summary>The newest bookings under their days; the curve always runs over the whole ledger.</summary>
    public static IReadOnlyList<MoneyDay> Days(IReadOnlyList<KassenBuchungDisplay> ledger, string? booker, int take, DateTime now, CashOutlook? outlook = null)
        => ledger.Select((row, at) => (Row: row, At: at))
            .Where(r => booker is null || r.Row.Buchung.BookedById == booker)
            .Take(take)
            .GroupBy(r => MonthWords.Local(r.Row.Buchung.Timestamp).Date)
            .Select(g => new MoneyDay(WhenWords.Day(g.Key, now), g.Select(r => Row(r.Row, Curve(ledger, r.At, outlook))).ToList()))
            .ToList();

    /// <summary>The balance over the bookings around the chosen one; without one it ends today.</summary>
    /// <param name="outlook">Lets the curve run on to the day it is empty.</param>
    public static Scene Curve(IReadOnlyList<KassenBuchungDisplay> newestFirst, int at = 0, CashOutlook? outlook = null)
    {
        // an older booking moves the window
        var from = Math.Clamp(at - CurveLimit / 2, 0, Math.Max(0, newestFirst.Count - CurveLimit));
        var shown = newestFirst.Skip(from).Take(CurveLimit).Reverse().ToList();
        return MoneyScenes.Balance(shown.Select(r => r.BalanceAfter).ToList(), shown.Count - 1 - (at - from),
            // only behind the newest booking
            from == 0 && outlook is { EmptyOn: { } day, DaysLeft: <= TwoYears } ? $"leer am {Day(day)}" : null);
    }

    /// <summary>What a booking was for, else its kind.</summary>
    public static string Title(KassenBuchung booking)
        => string.IsNullOrWhiteSpace(booking.Reason) ? $"{KassenBuchungArtDisplay.Name(booking.Kind)} ohne Grund" : booking.Reason;

    private static MoneyRow Row(KassenBuchungDisplay row, Scene curve)
    {
        var b = row.Buchung;
        var set = b.Kind == KassenBuchungArt.Korrektur ? ", Stand gesetzt" : string.Empty;
        return new MoneyRow(Title(b), row.Delta, $"{row.BookedByCodename} um {WhenWords.Time(MonthWords.Local(b.Timestamp))}{set}, {b.CaseNumber}", curve, Address(b.Id))
        {
            Shown = Money.Signed(row.Delta),
            Preview = new PreviewView(Title(b), null,
                [("Danach in der Kasse", Money.Format(row.BalanceAfter)), ("Art", KassenBuchungArtDisplay.Name(b.Kind)), ("Gebucht von", row.BookedByCodename)]) { Agents = NamedAgent.Of(b.BookedById, row.BookedByCodename) },
            Also = row.FinancingRequestId is { } request ? ("Antrag", $"/finanzierungen/{request}") : null,
        };
    }

    // ---------- templates ----------

    public static string Template(KassenBuchungVorlage template) => $"{KassenBuchungArtDisplay.Sign(template.Kind)}{Money.Format(template.Amount)}";

    public static IReadOnlyList<EntryView> Templates(IReadOnlyList<KassenBuchungVorlage> templates)
        => templates.Select(v => new EntryView(v.Name, v.IsActive ? Template(v) : "Abgeschaltet",
                string.IsNullOrWhiteSpace(v.Reason) ? KassenKontoDisplay.Name(v.Account) : $"{KassenKontoDisplay.Name(v.Account)}, {v.Reason}",
                Scene: MoneyScenes.Stacks([new CoinStack(v.Name, v.Amount, v.Amount)])))
            .ToList();

    /// <summary>What a booking does to the balance, while it is typed.</summary>
    public static string Projection(KassenKonto account, decimal now, decimal after)
        => after < 0 ? $"So viel ist nicht da: Im {KassenKontoDisplay.Name(account)} liegen {Money.Format(now)}, es fehlen {Money.Format(-after)}."
            : after == now ? $"Im {KassenKontoDisplay.Name(account)} liegen {Money.Format(now)}."
            : $"Im {KassenKontoDisplay.Name(account)} liegen {Money.Format(now)}, danach sind es {Money.Format(after)}.";

    // ---------- bounties ----------

    /// <summary>What both accounts owe in bounties against what they hold; null when it could not be read.</summary>
    public static InsightView Bounties(IReadOnlyList<BountyCoverage>? coverage)
    {
        const string question = "Reicht es für das Kopfgeld?";
        if (coverage is null)
        {
            return new(question, [Insight.Nothing("deckung", "Deckung", "Das ließ sich gerade nicht nachrechnen. Lade die Seite neu.")]);
        }
        var missing = coverage.Where(c => c.IsShort).ToList();
        var sentence = missing.Count > 0
                ? $"{NumberWords.Start(NumberWords.Join(missing.Select(c => $"im {KassenKontoDisplay.Name(c.Account)} fehlen {Money.Format(c.Shortfall)}").ToList()))}, wenn alles fällig wird."
            : coverage.All(c => c.Owed == 0) ? "Gerade ist kein Kopfgeld versprochen."
            : "Ja, beide Kassen decken alles, was versprochen ist.";
        return new(question,
        [
            Insight.Whole("deckung", "Deckung", sentence,
                coverage.Select(c => new InsightRow(Money.Format(c.Owed), KassenKontoDisplay.Name(c.Account), $"von {Money.Format(c.Balance)}",
                    AreaPages.Cash.Of(Tab(c.Account)),
                    new PreviewView(c.IsShort ? $"{Money.Format(c.Shortfall)} fehlen, wenn alles fällig wird." : "Gedeckt.", null,
                        [("Versprochen", Money.Format(c.Owed)), ("In der Kasse", Money.Format(c.Balance))]), c.IsShort)).ToList(),
                current => AnalysisScenes.Glasses(coverage.Select(c => (KassenKontoDisplay.Name(c.Account), (double)c.Owed, (double)c.Balance)).ToList(), current)) with
            {
                Wide = true,
                Note = "Gerechnet wird mit dem Kopfgeld, das das FIB zugesagt hat, und mit dem, was Private schon eingezahlt haben. Eine Einzahlung hebt den Stand und ist trotzdem schon vergeben.",
            },
        ]);
    }
}
