using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>Everything that can be done to an application from its record.</summary>
public enum ApplicationAction
{
    StartCheck,
    SecurityPassed,
    SecurityFailed,
    Invite,
    Accept,
    Reject,
    Close,
    Correct,
    Promote,
    Reopen,
    OverrideReject,
    OverrideAccept,
    AssignSelf,
}

/// <summary>What the next action depends on.</summary>
public sealed record ApplicationStep(BewerbungKind Kind, BewerbungStatus Status, bool? SecurityPassed, bool HasHandler,
    bool Mine, bool ToGrade, bool Promoted);

/// <summary>What a viewer may do with applications.</summary>
public sealed record ApplicationViewer(bool Staff, bool Write, bool Leadership, bool Demo)
{
    public static ApplicationViewer From(ClaimsPrincipal user)
        => new(user.MayStaffing() && !user.IsPartner(), user.MayStaffingWrite(), user.IsLeadership(), user.IsDemo());
}

/// <summary>The main button, the buttons beside it and what stands under "Mehr".</summary>
public sealed record ApplicationNext(ApplicationAction? Main, IReadOnlyList<ApplicationAction> Beside,
    IReadOnlyList<ApplicationAction> More)
{
    public static ApplicationNext Nothing { get; } = new(null, [], []);

    /// <summary>The action is offered somewhere.</summary>
    public bool Offers(ApplicationAction action) => Main == action || Beside.Contains(action) || More.Contains(action);
}

/// <summary>The steps of the procedure and what each asks next.</summary>
public static class ApplicationSteps
{
    /// <summary>The five steps in order.</summary>
    public static readonly IReadOnlyList<string> Words =
        ["Eingereicht", "Sicherheitsüberprüfung", "Test", "Gespräch", "Entscheidung"];

    /// <summary>Position in <see cref="Words"/>; every decision is the last one.</summary>
    public static int Index(BewerbungStatus status) => status switch
    {
        BewerbungStatus.Eingereicht => 0,
        BewerbungStatus.InSicherheitspruefung => 1,
        BewerbungStatus.ImTest => 2,
        BewerbungStatus.ImVorstellungsgespraech => 3,
        _ => 4,
    };

    /// <summary>The step, or how it ended.</summary>
    public static string Word(BewerbungStatus status)
        => BewerbungStatusDisplay.IsTerminal(status) ? BewerbungStatusDisplay.Name(status) : Words[Index(status)];

    public static string Label(ApplicationAction action) => action switch
    {
        ApplicationAction.StartCheck => "Sicherheitsüberprüfung starten",
        ApplicationAction.SecurityPassed => "Sicherheit bestanden",
        ApplicationAction.SecurityFailed => "Sicherheit nicht bestanden",
        ApplicationAction.Invite => "Zum Gespräch einladen",
        ApplicationAction.Accept => "Bewerbung annehmen",
        ApplicationAction.Reject => "Ablehnen",
        ApplicationAction.Close => "Bewerbung schließen",
        ApplicationAction.Correct => "Test korrigieren",
        ApplicationAction.Promote => "Zum Agent hochstufen",
        ApplicationAction.Reopen => "Wieder öffnen",
        ApplicationAction.OverrideReject => "Doch ablehnen",
        ApplicationAction.OverrideAccept => "Doch annehmen",
        _ => "Mir zuweisen",
    };

    /// <summary>What this viewer can do now; the services check every one again.</summary>
    public static ApplicationNext Next(ApplicationStep step, ApplicationViewer viewer)
    {
        if (!viewer.Staff || !viewer.Write)
        {
            return ApplicationNext.Nothing;
        }
        var promote = viewer.Leadership && !step.Promoted;
        var beside = new List<ApplicationAction>();
        var more = new List<ApplicationAction>();
        ApplicationAction? main = null;
        switch (step.Status)
        {
            case BewerbungStatus.Angenommen:
                main = promote ? ApplicationAction.Promote : null;
                more.Add(ApplicationAction.OverrideReject);
                more.Add(ApplicationAction.Reopen);
                break;
            case BewerbungStatus.Abgelehnt:
                main = ApplicationAction.Reopen;
                if (BewerbungFlow.IsTransitionAllowed(step.Kind, step.Status, BewerbungStatus.Angenommen, step.SecurityPassed))
                {
                    more.Add(ApplicationAction.OverrideAccept);
                }
                break;
            case BewerbungStatus.Geschlossen:
                break;
            default:
                main = Open(step);
                var checking = step.Status == BewerbungStatus.InSicherheitspruefung && step.SecurityPassed != true;
                if (checking)
                {
                    more.Add(ApplicationAction.SecurityFailed);
                }
                // the check may be skipped
                if ((checking && step.Kind == BewerbungKind.Schriftlich) || main == ApplicationAction.Correct)
                {
                    more.Add(ApplicationAction.Invite);
                }
                beside.Add(ApplicationAction.Reject);
                more.Add(ApplicationAction.Close);
                break;
        }
        // nobody has it yet: offer it openly
        if (!step.HasHandler && !BewerbungStatusDisplay.IsTerminal(step.Status))
        {
            beside.Add(ApplicationAction.AssignSelf);
        }
        else
        {
            more.Add(ApplicationAction.AssignSelf);
        }
        if (promote && main != ApplicationAction.Promote)
        {
            more.Add(ApplicationAction.Promote);
        }
        return new ApplicationNext(main, beside, more);
    }

    private static ApplicationAction Open(ApplicationStep step) => step.Status switch
    {
        BewerbungStatus.Eingereicht => ApplicationAction.StartCheck,
        BewerbungStatus.InSicherheitspruefung => step.SecurityPassed == true ? ApplicationAction.Invite : ApplicationAction.SecurityPassed,
        BewerbungStatus.ImTest => step.ToGrade ? ApplicationAction.Correct : ApplicationAction.Invite,
        // interview before the check existed
        _ => step.Kind == BewerbungKind.Muendlich && step.SecurityPassed != true ? ApplicationAction.StartCheck : ApplicationAction.Accept,
    };
}

/// <summary>One thing that waits on an application.</summary>
/// <param name="Chapter">Chapter of the record that deals with it.</param>
public sealed record ApplicationHint(string Title, string Sub, int Chapter, bool Pressing);

/// <summary>What waits, most pressing first.</summary>
public static class ApplicationHints
{
    public static IReadOnlyList<ApplicationHint> For(ApplicationStep step, bool messageWaiting, bool testExpired)
    {
        var hints = new List<ApplicationHint>();
        if (step.Status == BewerbungStatus.Angenommen && !step.Promoted)
        {
            hints.Add(new("Noch nicht zum Agent hochgestuft", "Die Annahme allein gibt keinen Zugang", ApplicationChapters.DecisionNumber, true));
        }
        if (BewerbungStatusDisplay.IsTerminal(step.Status))
        {
            return hints;
        }
        if (step.ToGrade)
        {
            hints.Add(new("Test wartet auf Korrektur", "Abgegeben und noch ohne Ergebnis", ApplicationChapters.TestNumber, true));
        }
        if (messageWaiting)
        {
            hints.Add(new("Nachricht vom Bewerber ist offen", "Die letzte Nachricht kam vom Bewerber", ApplicationChapters.MessagesNumber, false));
        }
        if (testExpired)
        {
            hints.Add(new("Testzeit ist abgelaufen", "Verlängern oder neu freigeben", ApplicationChapters.TestNumber, false));
        }
        if (step.Kind == BewerbungKind.Muendlich && step.Status == BewerbungStatus.ImVorstellungsgespraech && step.SecurityPassed != true)
        {
            hints.Add(new("Sicherheitsüberprüfung fehlt noch", "Vor der Annahme nötig", ApplicationChapters.CheckNumber, true));
        }
        return hints;
    }
}
