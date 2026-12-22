using System.Security.Claims;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Per-agency release state of a record or child item for a partner agency.</summary>
public record PartnerShareState(PartnerAgency Agency, bool Released, bool IncludesChildren, DateTime? ValidUntil = null);

/// <summary>Release of a record to a single partner account.</summary>
public record PartnerIndividualShareState(string AgentId, string Codename, PartnerAgency Agency, string? UnitId, bool IncludesChildren, DateTime? ValidUntil = null);

/// <summary>Release of a record or child item to one partner unit.</summary>
public record PartnerUnitShareState(string UnitId, PartnerAgency Agency, bool IncludesChildren, DateTime? ValidUntil = null);

/// <summary>Selectable partner account for an individual release.</summary>
public record PartnerAccountOption(string AgentId, string Codename, PartnerAgency Agency, string? UnitId);

/// <summary>Release coverage of one record type: releasable, released and still on FAP.</summary>
public record PartnerTypeShareSummary(string TypeKey, string DisplayName, int TotalRecords, int SharedRecords, int OnFap = 0);

/// <summary>Leadership-only partner releases: one active row per (entity, agency, account), whole-record or per child.</summary>
public interface IPartnerShareService
{
    /// <summary>Current release state per agency for a parent record (one entry per agency; excludes individual releases).</summary>
    Task<IReadOnlyList<PartnerShareState>> GetForRecordAsync(string entityType, string entityId, CancellationToken cancellationToken = default);

    /// <summary>Current release state per agency for a single child item (one entry per agency; excludes individual releases).</summary>
    Task<IReadOnlyList<PartnerShareState>> GetForChildAsync(string childType, string childId, CancellationToken cancellationToken = default);

    /// <summary>Individual account releases for a parent record.</summary>
    Task<IReadOnlyList<PartnerIndividualShareState>> GetIndividualSharesForRecordAsync(string entityType, string entityId, CancellationToken cancellationToken = default);

    /// <summary>Active unit releases of a record or child item.</summary>
    Task<IReadOnlyList<PartnerUnitShareState>> GetUnitSharesAsync(string entityType, string entityId, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the release to one partner unit; validUntil applies when setExpiry (null = unlimited, past rejected). Leadership.</summary>
    Task SetUnitAsync(string entityType, string entityId, string partnerUnitId, bool released, bool includesChildren,
        bool setExpiry, DateTime? validUntil, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Active partner accounts that can receive an individual release.</summary>
    Task<IReadOnlyList<PartnerAccountOption>> GetSelectablePartnersAsync(CancellationToken cancellationToken = default);

    /// <summary>Set/clear the parent release for one agency; includesChildren = whole record.</summary>
    Task SetParentAsync(string entityType, string entityId, PartnerAgency agency, bool released, bool includesChildren, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Like <see cref="SetParentAsync(string, string, PartnerAgency, bool, bool, ClaimsPrincipal, bool, CancellationToken)"/> but also sets the end date (null = unlimited); a past date is rejected.</summary>
    Task SetParentAsync(string entityType, string entityId, PartnerAgency agency, bool released, bool includesChildren, DateTime? validUntil, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the release of a single child item for one agency.</summary>
    Task SetChildAsync(string childType, string childId, PartnerAgency agency, bool released, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the parent release for a single partner account; agency is taken from the account.</summary>
    Task SetIndividualParentAsync(string entityType, string entityId, string partnerAgentId, bool released, bool includesChildren, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Like <see cref="SetIndividualParentAsync(string, string, string, bool, bool, ClaimsPrincipal, bool, CancellationToken)"/> but also sets the end date (null = unlimited); a past date is rejected.</summary>
    Task SetIndividualParentAsync(string entityType, string entityId, string partnerAgentId, bool released, bool includesChildren, DateTime? validUntil, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Extend, shorten or clear (null) the end date of an existing release; partnerAgentId null = the agency-wide one. A past date is rejected.</summary>
    Task SetValidUntilAsync(string entityType, string entityId, PartnerAgency agency, string? partnerAgentId, DateTime? validUntil, ClaimsPrincipal actor, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Release coverage per releasable type for one agency (agency-wide shares only).</summary>
    Task<IReadOnlyList<PartnerTypeShareSummary>> GetTypeSummariesAsync(PartnerAgency agency, CancellationToken cancellationToken = default);

    /// <summary>Release or withdraw a whole record type for one agency at once; returns how many records were newly released (or withdrawn).</summary>
    Task<int> SetTypeAsync(string entityType, PartnerAgency agency, bool released, bool includesChildren, ClaimsPrincipal actor, bool openRecords = false, CancellationToken cancellationToken = default);

    // ---- Request workflow (agents below leadership submit; leadership decides) ----

    /// <summary>Submit a release request for a record to an agency; any non-partner write-access agent may call this. validUntil is the wished end date (null = unlimited).</summary>
    Task RequestPartnerShareAsync(ClaimsPrincipal actor, string entityType, string entityId,
        PartnerAgency agency, string? partnerAgentId, bool includesChildren, string justification,
        DateTime? validUntil = null, CancellationToken cancellationToken = default);

    /// <summary>Pending partner-release requests (leadership inbox).</summary>
    Task<List<Request>> GetPendingPartnerShareRequestsAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Approve a pending partner-release request; creates the PartnerShare and marks the request Approved.</summary>
    Task ApprovePartnerShareRequestAsync(ClaimsPrincipal actor, string requestId, string? note,
        bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Reject a pending partner-release request.</summary>
    Task RejectPartnerShareRequestAsync(ClaimsPrincipal actor, string requestId, string? note,
        CancellationToken cancellationToken = default);

    /// <summary>A partner asks in free text for records it cannot see yet; needs the agency's inquiry function. Notifies leadership.</summary>
    Task SubmitPartnerInquiryAsync(ClaimsPrincipal actor, string target, string justification,
        CancellationToken cancellationToken = default);

    /// <summary>The viewer's own inquiries, newest first.</summary>
    Task<List<Request>> GetMyPartnerInquiriesAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Open partner inquiries (leadership inbox).</summary>
    Task<List<Request>> GetPendingPartnerInquiriesAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Answers an inquiry by releasing one chosen record to the agency or the asking account; notifies the asker.</summary>
    Task ApprovePartnerInquiryAsync(ClaimsPrincipal actor, string requestId, string entityType, string entityId,
        bool toAccountOnly, bool includesChildren, string? note, bool openRecord = false, CancellationToken cancellationToken = default);

    /// <summary>Declines an inquiry; notifies the asker.</summary>
    Task RejectPartnerInquiryAsync(ClaimsPrincipal actor, string requestId, string? note,
        CancellationToken cancellationToken = default);
}
