using System.Security.Claims;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Services;

/// <summary>Operations/mission reports: list/detail, CRUD, classification, involved agents and history.</summary>
public interface IOperationService
{
    Task<List<Operation>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);

    /// <summary>The list with each row's agents, leads first; partners get none.</summary>
    Task<List<OperationListItem>> GetListWithAgentsAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default);

    /// <summary>One page of the operation list with the total of the filtered query.</summary>
    Task<ListPage<OperationListRow>> GetPageAsync(OperationListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>All rows of the filtered operation list in page order.</summary>
    Task<IReadOnlyList<OperationListRow>> GetExportAsync(OperationListQuery query, ViewerScope scope, CancellationToken cancellationToken = default);

    Task<Operation?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>The record head without long text; null if hidden.</summary>
    Task<Operation?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>The long-text part of the record; null if hidden.</summary>
    Task<OperationBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Operation>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default);
    Task<List<Operation>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default);

    Task<Operation> CreateAsync(OperationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RefreshAsync(string id, OperationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Saves fields changed since load; refuses all if one changed meanwhile.</summary>
    Task<FieldPatchResult<OperationField>> RefreshAsync(string id, OperationInput input, OperationInput loaded,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Sets one field if it still holds the expected value.</summary>
    Task<FieldPatchResult<OperationField>> PatchFieldAsync(string id, FieldPatch<OperationField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default);
    /// <summary>Moves the record to the trash; the reason is required and lands on its timeline.</summary>
    Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Files the record away: out of listings, pickers and the default search, still fully readable.</summary>
    Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Brings the record back into the active stock.</summary>
    Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set classification; "Gesichert staatsgefährdend" requires Senior Special Agent+ or Admin, a downgrade a justification.</summary>
    Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Operations hand-linked to a faction or group as involved, newest deployment first; scope-filtered.</summary>
    Task<List<Operation>> GetLinkedAsync(string type, string id, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>NOOSE agents involved in the operation (investigation leads first).</summary>
    Task<List<OperationAgent>> GetAgentsAsync(string operationId, CancellationToken cancellationToken = default);

    /// <summary>Allocations marked as investigation lead.</summary>
    Task<List<OperationAgent>> GetInvestigationLeadAsync(string operationId, CancellationToken cancellationToken = default);

    /// <summary>Investigation lead of a record the viewer may see; empty otherwise.</summary>
    Task<List<OperationAgent>> GetInvestigationLeadAsync(string operationId, ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Allocate an agent; lead flag is leadership-only.</summary>
    Task AgentAllocateAsync(string operationId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Set/clear the investigation-lead flag; leadership only.</summary>
    Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Audit entries for the operation and its allocations/relations; visibility-filtered.</summary>
    Task<List<AuditLog>> GetHistoryAsync(string operationId, ViewerScope scope, CancellationToken cancellationToken = default);
}
