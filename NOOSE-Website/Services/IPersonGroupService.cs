using System.Security.Claims;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Services;

/// <summary>Business logic for person-group records: list/detail, CRUD, classification, members, assigned agents, progress, history.</summary>
public interface IPersonGroupService
{
    Task<List<PersonGroup>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);

    /// <summary>One page of the group list, filtered and sorted in the database.</summary>
    Task<ListPage<GroupListRow>> GetPageAsync(GroupListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Every row of the filtered group list in page order.</summary>
    Task<IReadOnlyList<GroupListRow>> GetExportAsync(GroupListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<PersonGroup?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Light group head without long text; null if hidden.</summary>
    Task<PersonGroup?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Targets and description of the group; null if not visible.</summary>
    Task<PersonGroupBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<PersonGroup>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<PersonGroup>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    Task<PersonGroup> CreateAsync(PersonGroupInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, PersonGroupInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<PersonGroupField>> RefreshAsync(string id, PersonGroupInput input, PersonGroupInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one field; reports the current value when someone else changed it.</summary>
    Task<FieldPatchResult<PersonGroupField>> PatchFieldAsync(string id, FieldPatch<PersonGroupField> patch, string? secrecyReason, ClaimsPrincipal actor,
        IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default);
    /// <summary>Moves the record to the trash; the reason is required and lands on its timeline.</summary>
    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Files the record away: out of listings, pickers and the default search, still fully readable.</summary>
    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Brings the record back into the active stock.</summary>
    Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set classification. "Secured state-threatening" requires Senior Special Agent+ or Admin; a downgrade requires a justification.</summary>
    Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Group members incl. person; only persons the viewer may see.</summary>
    Task<List<PersonGroupMember>> GetMembersAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default);
    Task MemberAddAsync(string groupId, GroupMemberInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task MemberChangeAsync(string memberId, string? role, bool isLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Agents assigned to the group (incl. agent data; investigation leads first).</summary>
    Task<List<PersonGroupAgent>> GetAgentsAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Assignments marked as investigation lead (incl. agent data).</summary>
    Task<List<PersonGroupAgent>> GetInvestigationLeadAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Investigation leads of a group the viewer may see; empty otherwise.</summary>
    Task<List<PersonGroupAgent>> GetInvestigationLeadAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Assign agent. Leadership or record investigation lead; as-lead flag only by leadership.</summary>
    Task AgentAllocateAsync(string groupId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Remove assignment. Leadership or record investigation lead.</summary>
    Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the investigation-lead mark on an assignment - leadership only.</summary>
    Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Capture progress x/y (x = recorded members with a live record, y = estimated size).</summary>
    Task<PersonGroupProgress> GetProgressAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Capture progress of a group the viewer may see; zero otherwise.</summary>
    Task<PersonGroupProgress> GetProgressAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Audit entries of the group and its memberships (record history; classified-filtered).</summary>
    Task<List<AuditLog>> GetHistoryAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Group photos (title image first, then by capture time).</summary>
    Task<List<PersonGroupPhoto>> GetPhotosAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Loads a photo with its group for the protected endpoint, gated to the viewer (partner: child-release gated); null if not visible.</summary>
    Task<PersonGroupPhoto?> GetPhotoWithGroupAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Add a photo; the first photo becomes the title image.</summary>
    Task<PersonGroupPhoto> PhotoAddAsync(string groupId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Mark the given photo as title image; clears the flag on all others.</summary>
    Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
