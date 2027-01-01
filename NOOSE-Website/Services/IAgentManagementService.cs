using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services;

/// <summary>Account management for leadership/admin: release inbox, rank/role assignment, kill-switch. Block/unblock/rank changes rotate the SecurityStamp and end the agent's sessions.</summary>
public interface IAgentManagementService
{
    Task<List<Agent>> GetPendingAsync(CancellationToken cancellationToken = default);
    Task<List<Agent>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Every agent a picker may offer, sorted by codename; see <see cref="AgentSelection"/>.</summary>
    /// <remarks>Team leads and partners are never selectable, no matter which flags they carry.</remarks>
    Task<List<Agent>> GetSelectableAsync(CancellationToken cancellationToken = default);

    /// <summary>Selectable agents plus terminated in-house ones, sorted by codename; for paperwork about leavers.</summary>
    Task<List<Agent>> GetSelectableOrLeftAsync(CancellationToken cancellationToken = default);

    Task<Agent?> FindAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>Free badge numbers, including the target's already assigned legacy value.</summary>
    Task<List<string>> GetAvailableBadgeNumbersAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>Release a pending account with rank, division, department and flag.</summary>
    /// <remarks>From Special Agent up a <paramref name="department"/> is required.</remarks>
    Task ReleaseAsync(string agentId, Rank rank, Division division, bool isHRB, bool confirmOverLimit, ClaimsPrincipal actor,
        string? mentorId = null, Department? department = null);

    /// <summary>Release a pending account as an external partner; no rank or internal flags, read-only on released records.</summary>
    Task ReleaseAsPartnerAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor);

    /// <summary>Reject a registration; status becomes Blocked with a reason.</summary>
    Task RejectAsync(string agentId, string reason, ClaimsPrincipal actor);

    /// <summary>Promote an applicant directly to an active agent, leadership only.</summary>
    /// <remarks>From Special Agent up a <paramref name="department"/> is required.</remarks>
    Task PromoteApplicantToAgentAsync(string applicantUserId, Rank rank, Division division, bool isHRB, bool confirmOverLimit, ClaimsPrincipal actor,
        string? mentorId = null, Department? department = null);

    /// <summary>Turn a citizen account into an applicant so it can use the applicant portal; the citizen area stays open.</summary>
    Task<Agent> StartApplicationAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Set an agent's master data; codename is required.</summary>
    Task MasterDataChangeAsync(string agentId, string? realName, string codename, string? badgeNumber, ClaimsPrincipal actor);

    /// <summary>Stage a self master-data change until leadership approves.</summary>
    Task NameChangeRequestAsync(string agentId, string? realName, string codename, string? badgeNumber, ClaimsPrincipal actor);

    /// <summary>Pending name-change requests for the release inbox.</summary>
    Task<List<Agent>> GetPendingNameChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Approve the pending name-change request; applies staged values and ends sessions.</summary>
    Task NameChangeApproveAsync(string agentId, ClaimsPrincipal actor);

    /// <summary>Reject the pending name-change request; staged values are discarded.</summary>
    Task NameChangeRejectAsync(string agentId, string reason, ClaimsPrincipal actor);

    /// <summary>Set the own profile picture. Leadership applies instantly, everyone else stages it for release; a repeat call replaces a staged picture.</summary>
    Task AvatarSetAsync(string agentId, Stream content, string contentType, long sizeBytes, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Drop the profile picture including a staged one; own account, or any account for leadership (moderation).</summary>
    Task AvatarRemoveAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Store how an agent is drawn, null for the default head; own account, or any account for the personnel office.</summary>
    Task LookSetAsync(string agentId, PersonLook? look, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Staged profile pictures for the release inbox.</summary>
    Task<List<Agent>> GetPendingAvatarsAsync(CancellationToken cancellationToken = default);

    /// <summary>Approve the staged profile picture; replaces the active one.</summary>
    Task AvatarApproveAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Reject the staged profile picture; the active one stays.</summary>
    Task AvatarRejectAsync(string agentId, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Resolve the owner of a stored picture file; the serving endpoint's only way into the data.</summary>
    Task<Agent?> FindByAvatarFileAsync(string fileName, CancellationToken cancellationToken = default);

    /// <summary>Set the rank of an agent; which rank for whom is the fine gate of <see cref="PromotionRules"/>. Rotates the SecurityStamp.</summary>
    /// <remarks>Entering Special Agent needs a department, a blocked promotion an override reason.</remarks>
    Task RankChangeAsync(string agentId, Rank rank, bool confirmOverLimit, ClaimsPrincipal actor, Department? department = null,
        string? evaluationOverride = null);

    /// <summary>Move a partner account to another unit of its agency and set its lead flag; refreshes the claims.</summary>
    Task SetPartnerUnitAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor);

    /// <summary>Switch an active account to a partner agency, clearing rank, unit and flags.</summary>
    /// <remarks>An agent with a rank passes <see cref="PromotionRules.MayConvertToPartner"/> first.</remarks>
    Task ConvertToPartnerAsync(string agentId, string partnerUnitId, bool isUnitLead, ClaimsPrincipal actor);

    /// <summary>Switch an active partner account back to an internal FIB agent with the given rank; forces re-login.</summary>
    /// <remarks>From Special Agent up a <paramref name="department"/> is required.</remarks>
    Task ConvertToInternalAsync(string agentId, Rank rank, bool confirmOverLimit, ClaimsPrincipal actor, Department? department = null);

    /// <summary>Decide a promotion request, setting the rank on approval.</summary>
    /// <remarks>Lifting from below Special Agent needs a <paramref name="department"/>.</remarks>
    Task PromotionDecideAsync(string requestId, bool approved, string? note, bool confirmOverLimit, ClaimsPrincipal actor,
        Department? department = null, string? evaluationOverride = null);

    /// <summary>Move an agent to a division; Board or admin only. Writes the TRU flag with it and ends the agent's sessions.</summary>
    /// <remarks>A full division needs <paramref name="confirmOverLimit"/>, else a <see cref="DivisionLimitExceededException"/> asks for it.</remarks>
    Task DivisionSetAsync(string agentId, Division division, bool confirmOverLimit, ClaimsPrincipal actor,
        string? transferRequestId = null);

    /// <summary>Set the department of an active internal agent from Special Agent up, null only for the Board.</summary>
    Task DepartmentSetAsync(string agentId, Department? department, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set the Administration Division flag.</summary>
    Task HrbSetAsync(string agentId, bool isHRB, ClaimsPrincipal actor);
    Task AdminSetAsync(string agentId, bool isAdmin, ClaimsPrincipal actor);

    /// <summary>Mark/unmark an agent as FiveM team-lead; visibility marker only, grants no rights.</summary>
    Task TeamLeadSetAsync(string agentId, bool isTeamLead, ClaimsPrincipal actor);

    /// <summary>Kill-switch: status Blocked and end all sessions immediately.</summary>
    Task BlockAsync(string agentId, string reason, ClaimsPrincipal actor);

    /// <summary>Lift a block; status becomes Active. Refuses terminated agents - those go through the personnel file.</summary>
    Task UnblockAsync(string agentId, ClaimsPrincipal actor);

    /// <summary>Terminate an agent: status Terminated, admin rights dropped, no recruitment ban,
    /// sessions end at the next revalidation. Optionally files a personnel-file entry and posts a Discord embed.
    /// Leadership or the Administration Division (not against leadership, admins or its own members);
    /// blocked for self, related agents, applicants, the last admin, and bootstrap admins.</summary>
    Task TerminateAsync(string agentId, string reason, bool createNote, bool postDiscord,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Revoke a termination: status Active, termination fields cleared. Recruitment bans,
    /// the personnel-file entry and the audit trail are kept. Same gate as <see cref="TerminateAsync"/>.</summary>
    Task TerminationRevokeAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>End an active partner's access without a termination: status Civilian, partner unit, agency and
    /// flags cleared, sessions end at the next revalidation. The person keeps the citizen area and may apply again.
    /// Same gate as <see cref="TerminateAsync"/>; a reason is required and goes into the audit trail.</summary>
    Task EndPartnerAccessAsync(string agentId, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Hard-delete an agent: purge personnel/junction rows and drop the user (severs the Discord
    /// login, so a re-login creates a fresh Pending account). Keeps authored content and audit logs.
    /// Leadership only; blocked for self, the last admin, bootstrap admins, and anyone on the blacklist.</summary>
    Task DeleteAccountAsync(string agentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Ids of agents with a blacklist entry, the ones <see cref="DeleteAccountAsync"/> refuses. Leadership only.</summary>
    Task<HashSet<string>> GetBlacklistedAgentIdsAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
