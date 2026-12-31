namespace NOOSE_Website.Infrastructure;

/// <summary>When the notice about the New Year release is on the page.</summary>
public static class ReleaseCountdown
{
    /// <summary>Midnight in Berlin.</summary>
    public static readonly DateTimeOffset ReleaseAt = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));

    public static readonly DateTimeOffset ShowFrom = ReleaseAt.AddHours(-12);

    /// <summary>Hides the notice if the rollout never came.</summary>
    public static readonly DateTimeOffset HideFrom = ReleaseAt.AddMinutes(20);

    public static bool IsOver(DateTimeOffset now) => now >= HideFrom;
}
