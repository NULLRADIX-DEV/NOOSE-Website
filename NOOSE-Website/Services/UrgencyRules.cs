using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services;

/// <summary>What counts as urgent on a record, shared by the list hint and the record page.</summary>
public static class UrgencyRules
{
    /// <summary>Signed orders running out within this are urgent.</summary>
    public static readonly TimeSpan WarrantSoon = TimeSpan.FromDays(3);

    /// <summary>Line for a due follow-up.</summary>
    public static string FollowupDue(DateTime dueUtc, DateTime nowUtc)
        => $"Wiedervorlage {ListWording.Since(dueUtc, nowUtc)} fällig";

    /// <summary>Line for an order running out.</summary>
    public static string WarrantRunsOut(DateTime untilUtc, DateTime nowUtc)
        => $"Anordnung läuft {ListWording.Until(untilUtc, nowUtc)} ab";
}
