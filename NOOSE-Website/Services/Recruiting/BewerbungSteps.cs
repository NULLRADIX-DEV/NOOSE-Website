using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>One step of the procedure bar on the application page.</summary>
public sealed record BewerbungStep(BewerbungStatus Status, string Label, ProcedureStepState State) : ProcedureStep(Label, State);

/// <summary>Internal procedure bar: real stages in application order.</summary>
public static class BewerbungSteps
{
    /// <summary>Stage order of a written or an oral application, ending with the decision.</summary>
    public static IReadOnlyList<BewerbungStatus> Order(BewerbungKind kind) => kind == BewerbungKind.Muendlich
        ? [BewerbungStatus.Eingereicht, BewerbungStatus.ImVorstellungsgespraech, BewerbungStatus.InSicherheitspruefung, BewerbungStatus.Angenommen]
        : [BewerbungStatus.Eingereicht, BewerbungStatus.InSicherheitspruefung, BewerbungStatus.ImTest, BewerbungStatus.ImVorstellungsgespraech, BewerbungStatus.Angenommen];

    /// <summary>The bar for an application in this status.</summary>
    /// <remarks>A rejected or closed application keeps no last stage.</remarks>
    public static IReadOnlyList<BewerbungStep> For(BewerbungKind kind, BewerbungStatus status)
    {
        var order = Order(kind);
        if (status is BewerbungStatus.Abgelehnt or BewerbungStatus.Geschlossen)
        {
            return order
                .Select(s => s == BewerbungStatus.Angenommen
                    ? new BewerbungStep(status, BewerbungStatusDisplay.Name(status), ProcedureStepState.Stopped)
                    : new BewerbungStep(s, Label(s), ProcedureStepState.Open))
                .ToList();
        }
        if (status == BewerbungStatus.Angenommen)
        {
            return order
                .Select(s => new BewerbungStep(s, s == status ? BewerbungStatusDisplay.Name(s) : Label(s), ProcedureStepState.Done))
                .ToList();
        }
        var current = order.ToList().IndexOf(status);
        return order
            .Select((s, i) => new BewerbungStep(s, Label(s), i < current
                ? ProcedureStepState.Done
                : i == current ? ProcedureStepState.Current : ProcedureStepState.Open))
            .ToList();
    }

    /// <summary>What the stage asks of the case worker next; null once decided.</summary>
    public static string? NextStep(BewerbungKind kind, BewerbungStatus status, bool? securityPassed) => status switch
    {
        BewerbungStatus.Eingereicht when kind == BewerbungKind.Muendlich
            => "Bewerbung sichten und zum Vorstellungsgespräch einladen.",
        BewerbungStatus.Eingereicht => "Bewerbung sichten und die Sicherheitsüberprüfung starten.",
        BewerbungStatus.InSicherheitspruefung when securityPassed == true
            => "Die Sicherheitsüberprüfung ist bestanden. Die Bewerbung kann angenommen werden.",
        BewerbungStatus.InSicherheitspruefung => "Ergebnis der Sicherheitsüberprüfung eintragen.",
        BewerbungStatus.ImTest => "Eignungstest zuweisen und korrigieren, danach zum Gespräch.",
        BewerbungStatus.ImVorstellungsgespraech when kind == BewerbungKind.Muendlich
            => "Nach dem Gespräch die Sicherheitsüberprüfung starten oder ablehnen.",
        BewerbungStatus.ImVorstellungsgespraech => "Nach dem Gespräch annehmen oder ablehnen.",
        _ => null,
    };

    private static string Label(BewerbungStatus status) => status switch
    {
        BewerbungStatus.Eingereicht => "Eingang",
        BewerbungStatus.ImTest => "Eignungstest",
        BewerbungStatus.Angenommen => "Annahme",
        _ => BewerbungStatusDisplay.Name(status),
    };
}
