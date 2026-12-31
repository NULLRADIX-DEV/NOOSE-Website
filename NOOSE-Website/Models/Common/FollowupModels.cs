using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Common;

/// <summary>Input for a followup.</summary>
/// <param name="HasTime">False means the whole day of <paramref name="DueAt"/>.</param>
/// <param name="Lead">How long before its time it is announced; ignored for a whole day.</param>
public sealed record FollowupInput(DateTime DueAt, string? Note, string? ResponsibleAgentId, bool HasTime = false,
    ReminderLead Lead = ReminderLead.None);

/// <summary>A followup prepared for the record panel.</summary>
public sealed record FollowupItem(
    string Id,
    DateTime DueAt,
    string? Note,
    string? ResponsibleAgentId,
    string? ResponsibleCodename,
    bool Done,
    DateTime? DoneAt,
    bool Overdue,
    bool MayEdit,
    bool HasTime = false,
    ReminderLead Lead = ReminderLead.None,
    bool Notified = false);

/// <summary>A due followup resolved for the dashboard list.</summary>
public sealed record FollowupDashboardItem(
    string Id,
    string Display,
    string? Href,
    DateTime DueAt,
    string? Note,
    bool HasTime = false);

/// <summary>Where a follow-up stands on the personal plan.</summary>
public enum FollowupBucket
{
    Overdue,
    Today,
    ThisWeek,
    Later,
}

/// <summary>An open follow-up of the caller on a record they may see.</summary>
public sealed record FollowupPlanItem(
    string Id,
    string Display,
    string? Href,
    string RecordLabel,
    DateTime DueAt,
    string? Note,
    FollowupBucket Bucket,
    string EntityType = "",
    string EntityId = "",
    bool HasTime = false,
    ReminderLead Lead = ReminderLead.None);

/// <summary>The caller's plan; follow-ups on records they may not see are only counted.</summary>
public sealed record FollowupPlan(IReadOnlyList<FollowupPlanItem> Items, int Hidden, bool Capped);

/// <summary>One open follow-up in the backlog; an own one on a hidden record has null record fields.</summary>
public sealed record FollowupBacklogItem(
    string Id,
    bool RecordVisible,
    string? Display,
    string? Href,
    string? RecordLabel,
    string? Note,
    DateTime DueAt,
    int DaysOverdue,
    string? ResponsibleAgentId,
    string? ResponsibleCodename,
    bool ResponsibleSelectable,
    DateTime? EscalatedAt,
    bool HasTime = false);

/// <summary>The leadership backlog, oldest due first.</summary>
public sealed record FollowupBacklog(IReadOnlyList<FollowupBacklogItem> Items, bool Capped);
