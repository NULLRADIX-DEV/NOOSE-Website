using System.Security.Claims;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.Parties;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Services;

/// <summary>Business logic for party records: list/detail, CRUD, classification, members, assigned agents, history.</summary>
public interface IPartyService
{
    Task<List<Party>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);

    /// <summary>One page of the party list, filtered and sorted in the database.</summary>
    Task<ListPage<PartyListRow>> GetPageAsync(PartyListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Every row of the filtered party list in page order.</summary>
    Task<IReadOnlyList<PartyListRow>> GetExportAsync(PartyListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Party?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Light party head without long text; null if hidden.</summary>
    Task<Party?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Targets, description and remarks of the party; null if not visible.</summary>
    Task<PartyBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Party>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Party>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    Task<Party> CreateAsync(PartyInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, PartyInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<PartyField>> RefreshAsync(string id, PartyInput input, PartyInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one field; reports the current value when someone else changed it.</summary>
    Task<FieldPatchResult<PartyField>> PatchFieldAsync(string id, FieldPatch<PartyField> patch, string? secrecyReason, ClaimsPrincipal actor,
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

    /// <summary>Party members incl. person; only persons the viewer may see.</summary>
    Task<List<PartyMember>> GetMembersAsync(string partyId, ViewerScope scope, CancellationToken cancellationToken = default);
    Task MemberAddAsync(string partyId, PartyMemberInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task MemberChangeAsync(string memberId, string? role, bool isLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Agents assigned to the party (incl. agent data; investigation leads first).</summary>
    Task<List<PartyAgent>> GetAgentsAsync(string partyId, CancellationToken cancellationToken = default);

    /// <summary>Assignments marked as investigation lead (incl. agent data).</summary>
    Task<List<PartyAgent>> GetInvestigationLeadAsync(string partyId, CancellationToken cancellationToken = default);

    /// <summary>Investigation leads of a party the viewer may see; empty otherwise.</summary>
    Task<List<PartyAgent>> GetInvestigationLeadAsync(string partyId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Assign agent. Leadership or record investigation lead; as-lead flag only by leadership.</summary>
    Task AgentAllocateAsync(string partyId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Remove assignment. Leadership or record investigation lead.</summary>
    Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the investigation-lead mark on an assignment - leadership only.</summary>
    Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Audit entries of the party and its memberships (record history; classified-filtered).</summary>
    Task<List<AuditLog>> GetHistoryAsync(string partyId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Party photos (title image first, then by capture time).</summary>
    Task<List<PartyPhoto>> GetPhotosAsync(string partyId, CancellationToken cancellationToken = default);

    /// <summary>Loads a photo with its party for the protected endpoint, gated to the viewer (partner: child-release gated); null if not visible.</summary>
    Task<PartyPhoto?> GetPhotoWithPartyAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Add a photo; the first photo becomes the title image.</summary>
    Task<PartyPhoto> PhotoAddAsync(string partyId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Mark the given photo as title image; clears the flag on all others.</summary>
    Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
