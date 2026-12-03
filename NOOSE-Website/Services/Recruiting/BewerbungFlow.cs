using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Allowed status moves per application kind.</summary>
public static class BewerbungFlow
{
    private static readonly IReadOnlyList<BewerbungStatus> WrittenReopen =
    [
        BewerbungStatus.Eingereicht,
        BewerbungStatus.InSicherheitspruefung,
        BewerbungStatus.ImTest,
        BewerbungStatus.ImVorstellungsgespraech,
    ];

    private static readonly IReadOnlyList<BewerbungStatus> OralReopen =
    [
        BewerbungStatus.Eingereicht,
        BewerbungStatus.ImVorstellungsgespraech,
        BewerbungStatus.InSicherheitspruefung,
    ];

    /// <summary>Whether an application of this kind may move from current to target.</summary>
    public static bool IsTransitionAllowed(BewerbungKind kind, BewerbungStatus current, BewerbungStatus target, bool? securityPassed)
    {
        // re-deciding stays open
        if ((current, target) is (BewerbungStatus.Angenommen, BewerbungStatus.Abgelehnt))
        {
            return true;
        }
        if ((current, target) is (BewerbungStatus.Abgelehnt, BewerbungStatus.Angenommen))
        {
            return kind == BewerbungKind.Schriftlich || securityPassed == true;
        }
        if (BewerbungStatusDisplay.IsTerminal(current))
        {
            return false;
        }
        if (target is BewerbungStatus.Abgelehnt or BewerbungStatus.Geschlossen)
        {
            return true;
        }
        return kind == BewerbungKind.Muendlich
            ? (current, target) switch
            {
                (BewerbungStatus.Eingereicht, BewerbungStatus.ImVorstellungsgespraech) => true,
                (BewerbungStatus.ImVorstellungsgespraech, BewerbungStatus.InSicherheitspruefung) => true,
                (BewerbungStatus.InSicherheitspruefung, BewerbungStatus.Angenommen) => securityPassed == true,
                _ => false,
            }
            : (current, target) switch
            {
                (BewerbungStatus.Eingereicht, BewerbungStatus.InSicherheitspruefung) => true,
                (BewerbungStatus.InSicherheitspruefung, BewerbungStatus.ImTest) => true,
                (BewerbungStatus.InSicherheitspruefung, BewerbungStatus.ImVorstellungsgespraech) => true,
                (BewerbungStatus.ImTest, BewerbungStatus.ImVorstellungsgespraech) => true,
                (BewerbungStatus.ImVorstellungsgespraech, BewerbungStatus.Angenommen) => true,
                _ => false,
            };
    }

    /// <summary>Open stages a decided application of this kind may go back to.</summary>
    public static IReadOnlyList<BewerbungStatus> ReopenTargets(BewerbungKind kind)
        => kind == BewerbungKind.Muendlich ? OralReopen : WrittenReopen;

    /// <summary>Whether reopening into target means the security check runs again.</summary>
    public static bool ResetsSecurity(BewerbungKind kind, BewerbungStatus target)
        => kind == BewerbungKind.Muendlich
            ? OralReopen.Contains(target)
            : target is BewerbungStatus.Eingereicht or BewerbungStatus.InSicherheitspruefung;

    /// <summary>Written applications get their security document as soon as someone takes them.</summary>
    public static bool CreatesCheckOnAssign(BewerbungKind kind) => kind == BewerbungKind.Schriftlich;
}
