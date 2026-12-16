using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Wake-up delays of a death countdown.</summary>
public static class CountdownRules
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Past = TimeSpan.FromSeconds(1);

    /// <summary>Delay until the next tick; null outside the death window.</summary>
    public static TimeSpan? NextDelay(LifeStatus status, DateTime? deadUntil, DateTime nowUtc, bool visible)
    {
        if (!LifeStatusLogic.IsDeadWindow(status, deadUntil, nowUtc) || deadUntil is not { } until)
        {
            return null;
        }
        var expiry = until - nowUtc + Past;
        return visible && expiry > Tick ? Tick : expiry;
    }
}
