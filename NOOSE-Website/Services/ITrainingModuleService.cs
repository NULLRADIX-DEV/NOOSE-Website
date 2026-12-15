using System.Security.Claims;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Services;

/// <summary>Training modules and their per-agent completion.</summary>
public interface ITrainingModuleService
{
    /// <summary>All modules including inactive, ordered by sort/name.</summary>
    Task<List<TrainingModule>> GetAllAsync(CancellationToken cancellationToken = default);
    /// <summary>Active modules only, ordered by sort/name.</summary>
    Task<List<TrainingModule>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<TrainingModule> CreateAsync(ModuleInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task UpdateAsync(string moduleId, ModuleInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task DeleteAsync(string moduleId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Course documents per module, only those the viewer may see.</summary>
    Task<Dictionary<string, List<ModuleDocumentRow>>> GetDocumentsAsync(IReadOnlyCollection<string> moduleIds, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);
    /// <summary>Attaches a visible library document to a module; leadership only.</summary>
    Task AddDocumentAsync(string moduleId, string documentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Detaches a document from its module; leadership only.</summary>
    Task RemoveDocumentAsync(string moduleDocumentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Modules relevant to a personnel file with the agent's completion status (active plus already completed).</summary>
    Task<List<AgentModuleStatus>> GetStatusForAgentAsync(string agentId, CancellationToken cancellationToken = default);
    /// <summary>Marks a module completed for an agent, once; rule in <see cref="Permission.RequireModuleMark"/>.</summary>
    Task<AgentModuleCompletion> MarkCompletedAsync(string agentId, string moduleId, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Removes a module completion for an agent; same rule as marking.</summary>
    Task UnmarkCompletedAsync(string completionId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
