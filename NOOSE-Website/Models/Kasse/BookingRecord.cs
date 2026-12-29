using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Kasse;

/// <summary>One booking on one screen: the amount, what for and what was left.</summary>
public static class BookingRecord
{
    public const string Comments = "kommentare";
    public const string History = OrgSections.Timeline;

    private const string Group = "Buchung";

    public static IReadOnlyList<SectionLink> Sections(KassenBuchung booking)
    {
        var record = CashWords.Address(booking.Id);
        return
        [
            new(OrgSections.List, "Zur Kasse", string.Empty, string.Empty, CashWords.Page(booking.Account)),
            new(OrgSections.Overview, "Überblick", Group, "Worum ging es?", record),
            new(Comments, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Comments}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>A correction has no direction, it says the new balance.</summary>
    public static string Name(KassenBuchungDisplay row)
        => row.Buchung.Kind == KassenBuchungArt.Korrektur ? Money.Format(row.Buchung.Amount) : Money.Signed(row.Delta);

    public static Scene Picture(KassenBuchungDisplay row) => MoneyScenes.Booked(row.Delta, row.BalanceAfter);

    /// <summary>"Beschaffung Schutzausrüstung, bezahlt aus dem Grüngeld."</summary>
    public static string Sentence(KassenBuchungDisplay row)
    {
        var account = KassenKontoDisplay.Name(row.Buchung.Account);
        var reason = ListWording.Summary(row.Buchung.Reason);
        return row.Buchung.Kind switch
        {
            KassenBuchungArt.Auszahlung => reason is null ? $"Aus dem {account} bezahlt, ohne Angabe wofür." : PageText.Then(reason, $"bezahlt aus dem {account}."),
            KassenBuchungArt.Einzahlung => reason is null ? $"In das {account} eingezahlt, ohne Angabe woher." : PageText.Then(reason, $"eingezahlt in das {account}."),
            _ => reason is null ? $"Der Stand vom {account} wurde von Hand gesetzt." : $"Der Stand vom {account} wurde von Hand gesetzt: {reason.TrimEnd('.')}{(reason[^1] is '!' or '?' or '…' ? null : ".")}",
        };
    }

    public static IReadOnlyList<FactView> Facts(KassenBuchungDisplay row, DateTime now)
    {
        var at = MonthWords.Local(row.Buchung.Timestamp);
        return
        [
            new("Danach in der Kasse", Money.Format(row.BalanceAfter)),
            FactView.Agent("Gebucht von", row.Buchung.BookedById, row.BookedByCodename),
            new("Zeitpunkt", $"{WhenWords.Day(at, now)} um {WhenWords.Clock(at)}"),
        ];
    }

    /// <summary>What it was first, then what happened to the entry.</summary>
    /// <param name="timeline">Null while it loads.</param>
    public static IReadOnlyList<OverviewTopic> Topics(KassenBuchungDisplay row, IReadOnlyList<TimelineEntry>? timeline, IReadOnlyList<SectionLink> links)
    {
        var b = row.Buchung;
        var picture = Picture(row);
        List<FactView> facts =
        [
            new("Grund", string.IsNullOrWhiteSpace(b.Reason) ? "Nicht angegeben" : b.Reason),
            new("Kasse", KassenKontoDisplay.Name(b.Account), Href: CashWords.Page(b.Account)),
            new("Art", KassenBuchungArtDisplay.Name(b.Kind)),
            new("Antrag", row.FinancingRequestId is null ? null : row.FinancingCaseNumber ?? "Antrag öffnen", Href: $"/finanzierungen/{row.FinancingRequestId}"),
            new("Zeitpunkt", MonthWords.Moment(b.Timestamp)),
            new("Akte", b.CaseNumber),
        ];
        return
        [
            new(OverviewTopics.Profile, "Eckdaten", OverviewTopics.Lines(facts.Where(f => f.Value is not null)).ToList(), string.Empty, picture),
            OverviewTopics.Happened(timeline is null ? null : RecordEntries.Recent(timeline), "Seit der Buchung ist nichts passiert.", picture,
                links.FirstOrDefault(l => l.Slug == History) is { } way ? way with { Name = "Ganzer Zeitstrahl" } : null),
        ];
    }
}
