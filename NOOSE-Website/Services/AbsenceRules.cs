using System.Security.Claims;
using NOOSE_Website.Authorization;

namespace NOOSE_Website.Services;

/// <summary>Who may change or delete an absence.</summary>
public static class AbsenceRules
{
    /// <summary>How long an owner may still fix a fresh entry, whatever its period.</summary>
    public static readonly TimeSpan CorrectionWindow = TimeSpan.FromHours(24);

    /// <summary>Leadership and the Administration Division manage every absence.</summary>
    public static bool MayManage(ClaimsPrincipal actor) => actor.IsLeadership() || actor.IsAdministrationMember();

    /// <summary>An owner may change a running or upcoming absence, and any entry inside the correction window.</summary>
    public static bool OwnerMayChange(DateOnly toDate, DateTime createdAtUtc, DateOnly today, DateTime nowUtc)
        => toDate >= today || IsFresh(createdAtUtc, nowUtc);

    /// <summary>Filed no longer ago than the correction window.</summary>
    public static bool IsFresh(DateTime createdAtUtc, DateTime nowUtc) => nowUtc - createdAtUtc <= CorrectionWindow;
}
