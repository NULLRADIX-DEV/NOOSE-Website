using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services.Public;

/// <summary>The triage bar of a tip: received, taken over, checked, decided.</summary>
public static class TipSteps
{
    /// <summary>The four steps for a tip in this status.</summary>
    public static IReadOnlyList<ProcedureStep> For(TipStatus status, bool hasHandler)
    {
        var closed = TipRules.IsClosed(status);
        var takenOver = hasHandler || closed;
        var check = status == TipStatus.Rueckfrage ? "Rückfrage" : "Prüfung";
        return
        [
            new("Eingang", ProcedureStepState.Done),
            new("Übernommen", takenOver ? ProcedureStepState.Done : ProcedureStepState.Current),
            new(check, closed ? ProcedureStepState.Done : takenOver ? ProcedureStepState.Current : ProcedureStepState.Open),
            status switch
            {
                TipStatus.Verworfen => new(TipStatusDisplay.Name(status), ProcedureStepState.Stopped),
                TipStatus.Bestaetigt or TipStatus.FuehrteZurErgreifung => new(TipStatusDisplay.Name(status), ProcedureStepState.Done),
                _ => new("Entscheidung", ProcedureStepState.Open),
            },
        ];
    }

    /// <summary>What the desk does next; null once decided.</summary>
    public static string? NextStep(TipStatus status, bool hasHandler) => status switch
    {
        _ when TipRules.IsClosed(status) => null,
        _ when !hasHandler => "Hinweis übernehmen, damit klar ist, wer ihn prüft.",
        TipStatus.Neu => "Hinweis sichten und in Prüfung nehmen.",
        TipStatus.Rueckfrage => "Auf die Antwort des Hinweisgebers warten, dann weiter prüfen.",
        _ => "Hinweis prüfen und bestätigen oder verwerfen. Bei Bedarf beim Hinweisgeber nachfragen oder eine Akte daraus anlegen.",
    };
}
