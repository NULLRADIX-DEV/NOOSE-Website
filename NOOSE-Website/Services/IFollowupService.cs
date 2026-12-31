using System.Security.Claims;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Scheduled follow-ups/reminders on records; due ones notify the assignee and the record's followers.</summary>
public interface IFollowupService
{
    /// <summary>All follow-ups of a record (open first); empty when the record isn't visible to the caller.</summary>
    Task<List<FollowupItem>> GetForRecordAsync(string entityType, string entityId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Create a follow-up (record must be visible) and return its id; default assignee is the creator.</summary>
    Task<string> CreateAsync(string entityType, string entityId, FollowupInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves a changed follow-up; a new day, time or lead announces it again.</summary>
    Task RefreshAsync(string id, FollowupInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Marks it done; the responsible agent may even when the record is hidden from them.</summary>
    Task CompleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task ReopenAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Caller's open, due follow-ups (assigned or following), resolved to name + href and visibility-filtered. For the dashboard.</summary>
    Task<List<FollowupDashboardItem>> GetMyDueAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Like <see cref="GetMyDueAsync"/>, but everything due up to the given instant, so upcoming ones show too.</summary>
    Task<List<FollowupDashboardItem>> GetMineUntilAsync(ClaimsPrincipal actor, DateTime untilUtc, CancellationToken cancellationToken = default);

    /// <summary>Caller's open follow-ups as responsible, bucketed; ones on records they may not see are only counted.</summary>
    Task<FollowupPlan> GetMyPlanAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Moves the due date by a day or a week, counted from today when already overdue.</summary>
    Task PostponeAsync(string id, int days, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Open follow-ups on records the leader may see, plus their own unnamed ones on the rest.</summary>
    Task<FollowupBacklog> GetBacklogAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Hands an open follow-up to another selectable agent who may see its record; leadership only.</summary>
    Task ReassignAsync(string id, string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Tells leadership once per due date that follow-ups are long overdue; worker only, claims before it notifies.</summary>
    Task<int> EscalateOverdueAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}
