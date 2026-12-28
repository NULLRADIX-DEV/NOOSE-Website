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
        new("Bearbeiter", string.IsNullOrWhiteSpace(tip.HandlerCodename) ? "noch niemand" : tip.HandlerCodename,
            Urgent: tip.HandlerId is null && TipRules.IsOpen(tip.Status)),
        new("Priorität", tip.PriorityOverride is null ? $"{tip.Priority}" : $"{tip.Priority}, von Hand"
            + (string.IsNullOrWhiteSpace(tip.PriorityOverrideReason) ? "" : $": {tip.PriorityOverrideReason}")),
        new("Melder", $"{Sender(tip)}, {TipTrust.Label(tip.TrustTier)}"),
    ];

    public static string Handover(TipDetail tip)
        => tip.Handover is { } state ? TipHandoverDisplay.Name(state) : TipKindDisplay.Name(TipKind.Ergreifung);

    /// <summary>Where the tip stands and what comes next.</summary>
    public static string Progress(TipDetail tip)
    {
        var steps = TipSteps.For(tip.Status, tip.HandlerId is not null);
        var at = steps.Select((s, i) => (s, i)).Where(x => x.s.State is ProcedureStepState.Current or ProcedureStepState.Stopped)
            .Select(x => x.i).DefaultIfEmpty(steps.Count - 1).First();
        var words = $"Schritt {at + 1} von {steps.Count}: {steps[at].Label}.";
        return TipSteps.NextStep(tip.Status, tip.HandlerId is not null) is { } next
            ? $"{words} {next}"
            : $"Entschieden: {TipStatusDisplay.Name(tip.Status)}.";
    }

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
