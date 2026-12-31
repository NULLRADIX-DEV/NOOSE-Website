using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services;

/// <summary>What counts as urgent on a record, shared by the list hint and the record page.</summary>
public static class UrgencyRules
{
    /// <summary>Signed orders running out within this are urgent.</summary>
    public static readonly TimeSpan WarrantSoon = TimeSpan.FromDays(3);

    /// <summary>A planned operation starting within this is urgent.</summary>
    public static readonly TimeSpan OperationSoon = TimeSpan.FromHours(12);

    /// <summary>Line for such an operation.</summary>
    public const string StartsSoon = "Beginn in weniger als 12 Stunden";

    /// <summary>Line for a planned operation without grounds.</summary>
    public const string LegitimationMissing = "Legitimation fehlt noch";

    /// <summary>Line for a due follow-up.</summary>
    public static string FollowupDue(DateTime dueUtc, DateTime nowUtc, bool hasTime = false)
        => $"Reminder {(hasTime ? ReminderTimes.Since(dueUtc, nowUtc) : ListWording.Since(dueUtc, nowUtc))} fällig";

    /// <summary>Line for an overdue task.</summary>
    public static string TaskDue(DateTime dueUtc, DateTime nowUtc)
        => $"Aufgabe {ListWording.Since(dueUtc, nowUtc)} fällig";

    /// <summary>Line for an order running out.</summary>
    public static string WarrantRunsOut(DateTime untilUtc, DateTime nowUtc)
        => $"Anordnung läuft {ListWording.Until(untilUtc, nowUtc)} ab";
}
