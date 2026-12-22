using System.Security.Claims;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

/// <summary>Faction records: list/detail, CRUD, classification, members, agents, history.</summary>
public interface IFactionService
{
    Task<List<Faction>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);
    /// <summary>One page of the faction list, filtered and sorted in the database.</summary>
    Task<ListPage<FactionListRow>> GetPageAsync(FactionListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Every row of the filtered faction list in page order.</summary>
    Task<IReadOnlyList<FactionListRow>> GetExportAsync(FactionListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Faction?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Light faction head without long text, stock and threat JSON; null if hidden.</summary>
    Task<Faction?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Long text, ranks and stock of the faction; null if not visible.</summary>
    Task<FactionBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Threat breakdown JSON, redacted for partners; null if not visible.</summary>
    Task<string?> GetThreatDetailJsonAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Faction>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Faction>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    Task<Faction> CreateAsync(FactionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, FactionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<FactionField>> RefreshAsync(string id, FactionInput input, FactionInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Saves one field; reports the current value when someone else changed it.</summary>
    Task<FieldPatchResult<FactionField>> PatchFieldAsync(string id, FieldPatch<FactionField> patch, string? secrecyReason, ClaimsPrincipal actor,
        IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default);


    /// <summary>Moves the record to the trash; the reason is required and lands on its timeline.</summary>
    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Files the record away: out of listings, pickers and the default search, still fully readable.</summary>
    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Brings the record back into the active stock.</summary>
    Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set classification; "Gesichert staatsgefährdend" requires Senior Special Agent+ or Admin, a downgrade a justification.</summary>
    Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Append-only classification history of the faction, newest first; visibility-filtered.</summary>
    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<List<FactionMember>> GetMembersAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<DrugRoute>> GetRoutesAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Adds a membership; returns how many memberships in other factions were ended along with it.</summary>
    Task<int> MemberAddAsync(string factionId, MemberInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Bulk-reconcile members in one operation: add existing/new persons (deduplicated) and remove the given memberships. Recomputes the faction score once.</summary>
    Task<BulkMemberResult> MembersBulkApplyAsync(string factionId, IReadOnlyList<MemberInput> toAdd, IReadOnlyList<string> memberIdsToRemove, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <param name="status">Confirmed or suspected; null keeps the stored one.</param>
    Task MemberChangeAsync(string memberId, string? rank, bool isLead, ClaimsPrincipal actor,
        FactionMemberStatus? status = null, CancellationToken cancellationToken = default);
    Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>NOOSE agents allocated to the faction (investigation leads first).</summary>
    Task<List<FactionAgent>> GetAgentsAsync(string factionId, CancellationToken cancellationToken = default);

    /// <summary>Allocations marked as investigation lead.</summary>
    Task<List<FactionAgent>> GetInvestigationLeadAsync(string factionId, CancellationToken cancellationToken = default);

    /// <summary>Investigation leads of a faction the viewer may see; empty otherwise.</summary>
    Task<List<FactionAgent>> GetInvestigationLeadAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Allocate an agent; lead flag is leadership-only.</summary>
    Task AgentAllocateAsync(string factionId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the investigation-lead flag; leadership only.</summary>
    Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Audit entries for the faction and its memberships; visibility-filtered.</summary>
    Task<List<AuditLog>> GetHistoryAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Faction photos (title image first, then by capture time).</summary>
    Task<List<FactionPhoto>> GetPhotosAsync(string factionId, CancellationToken cancellationToken = default);

    /// <summary>Loads a photo with its faction for the protected endpoint, gated to the viewer (partner: child-release gated); null if not visible.</summary>
    Task<FactionPhoto?> GetPhotoWithFactionAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Add a photo; the first photo becomes the title image.</summary>
    Task<FactionPhoto> PhotoAddAsync(string factionId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Mark the given photo as title image; clears the flag on all others.</summary>
    Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
