namespace NOOSE_Website.Models.Enums;

/// <summary>How far an applicant is through their assigned test.</summary>
public enum TestAttemptState
{
    NotStarted = 0,
    Running = 1,
    Expired = 2,
    Submitted = 3,
}

/// <summary>Display labels and chip colors.</summary>
public static class TestAttemptStateDisplay
{
    public static string Name(TestAttemptState state) => state switch
    {
        TestAttemptState.NotStarted => "Nicht begonnen",
        TestAttemptState.Running => "Läuft",
        TestAttemptState.Expired => "Zeit abgelaufen",
        TestAttemptState.Submitted => "Abgegeben",
        _ => "—",
    };
}

/// <summary>Attempt state from the stored stamps; the deadline decides in the gap before finalisation.</summary>
/// <remarks>Four surfaces need this same classification, and without bUnit a static helper is the only
/// place the branching can be tested at all.</remarks>
public static class TestAttemptLogic
{
    /// <summary>Effective state; a deadline already past counts as expired even before anything closed it.</summary>
    public static TestAttemptState State(DateTime? startedAt, DateTime? deadlineAt, DateTime? completedAt,
        bool timedOut, DateTime now)
        => completedAt is not null
            ? (timedOut ? TestAttemptState.Expired : TestAttemptState.Submitted)
            : startedAt is null
                ? TestAttemptState.NotStarted
                : deadlineAt is { } due && due <= now
                    ? TestAttemptState.Expired
                    : TestAttemptState.Running;

    /// <summary>Minutes left, rounded up; null without a limit or once it ran out.</summary>
    public static int? RemainingMinutes(DateTime? deadlineAt, DateTime now)
        => deadlineAt is { } due && due > now ? (int)Math.Ceiling((due - now).TotalMinutes) : null;

    /// <summary>Countdown text, mm:ss below an hour and h:mm:ss from there; never negative.</summary>
    public static string Clock(TimeSpan left)
    {
        if (left < TimeSpan.Zero)
        {
            left = TimeSpan.Zero;
        }
        return left >= TimeSpan.FromHours(1)
            ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}"
            : $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
    }
}
