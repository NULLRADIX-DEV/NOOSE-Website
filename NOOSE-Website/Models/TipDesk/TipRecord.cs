using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.TipDesk;

/// <summary>What the page of one tip says; plain text only.</summary>
public static class TipRecord
{
    public static string Alias(TipDetail tip)
        => $"{(tip.Kind == TipKind.Ergreifung ? "Ergreifungsmeldung" : "Hinweis")}, {MonthWords.Moment(tip.CreatedAt)}";

    public static string Sender(TipDetail tip) => tip.CitizenName ?? "anonym";

    public static IReadOnlyList<FactView> Facts(TipDetail tip) =>
    [
        FactView.Agent("Bearbeiter", tip.HandlerId, tip.HandlerCodename, "noch niemand") with
        {
            Urgent = tip.HandlerId is null && TipRules.IsOpen(tip.Status),
        },
        new("Priorität", tip.PriorityOverride is null ? $"{tip.Priority}" : $"{tip.Priority}, von Hand"
            + (string.IsNullOrWhiteSpace(tip.PriorityOverrideReason) ? "" : $": {tip.PriorityOverrideReason}")),
        new("Melder", $"{Sender(tip)}, {TipTrust.Label(tip.TrustTier)}"),
    ];

    public static string Handover(TipDetail tip)
        => tip.Handover is { } state ? TipHandoverDisplay.Name(state) : TipKindDisplay.Name(TipKind.Ergreifung);

    /// <summary>Where the tip stands.</summary>
    public static string Standing(TipDetail tip)
        => TipRules.IsClosed(tip.Status) ? $"Entschieden: {TipStatusDisplay.Name(tip.Status)}."
            : tip.HandlerId is null ? "Noch niemand kümmert sich darum."
            : tip.Status == TipStatus.Rueckfrage ? "Wir warten auf eine Antwort des Melders."
            : $"{tip.HandlerCodename ?? "Jemand"} kümmert sich darum.";

    public static string TargetLabel(TipStatus target) => target switch
    {
        TipStatus.InPruefung => "In Prüfung nehmen",
        TipStatus.Rueckfrage => "Rückfrage stellen",
        TipStatus.Bestaetigt => "Bestätigen",
        TipStatus.Verworfen => "Verwerfen",
        _ => TipStatusDisplay.Name(target),
    };

    public static IReadOnlyList<EntryView> Duplicates(IReadOnlyList<TipDuplicateRow> rows)
        => rows.Select(r => new EntryView(r.CaseNumber, TipStatusDisplay.Name(r.Status), MonthWords.Moment(r.CreatedAt), r.Excerpt,
            TipPages.Record(r.Id))).ToList();
}
