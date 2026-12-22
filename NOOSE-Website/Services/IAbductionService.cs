using System.Security.Claims;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Documents abductions of NOOSE agents and the records they compromised.</summary>
/// <remarks>The incidents are open to every agent. A perpetrator or a compromised record the viewer may not open keeps its
/// line, without name and link.</remarks>
public interface IAbductionService
{
    Task<List<AbductionDisplay>> GetListAsync(ViewerScope viewer, CancellationToken cancellationToken = default);
    Task<AgentAbduction?> GetAsync(string id, CancellationToken cancellationToken = default);
    Task<AbductionDisplay?> GetDisplayAsync(string id, ViewerScope viewer, CancellationToken cancellationToken = default);
    Task<List<AbductionDisplay>> GetForVictimAsync(string agentId, ViewerScope viewer, CancellationToken cancellationToken = default);
    Task<List<AbductionDisplay>> GetForPerpetratorAsync(string perpetratorType, string perpetratorId, ViewerScope viewer, CancellationToken cancellationToken = default);
    Task<List<AgentAbduction>> GetTrashAsync(CancellationToken cancellationToken = default);

    Task<AgentAbduction> CreateAsync(AbductionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task UpdateAsync(string id, AbductionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    // ---- compromised records ----
    Task<AbductionCompromise> AddCompromiseAsync(string abductionId, string targetType, string targetId, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>Flips a compromise between "compromised" and "re-classified as normal".</summary>
    Task SetCompromiseStatusAsync(string compromiseId, CompromiseStatus status, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    Task RemoveCompromiseAsync(string compromiseId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
    /// <summary>All records compromised by live abductions; activeOnly hides ones re-classified as normal.</summary>
    Task<List<CompromisedRecord>> GetCompromisedRecordsAsync(ViewerScope viewer, bool activeOnly = true, CancellationToken cancellationToken = default);
    /// <summary>Compromise entries pointing at one record (both statuses), newest first.</summary>
    Task<List<CompromisedRecord>> GetForTargetAsync(string targetType, string targetId, ViewerScope viewer, CancellationToken cancellationToken = default);
    /// <summary>Still compromised entries pointing at one record, newest first.</summary>
    Task<List<CompromisedRecord>> GetActiveForTargetAsync(string targetType, string targetId, ViewerScope viewer, CancellationToken cancellationToken = default);
    /// <summary>Compromise entries of one abduction (both statuses), newest first.</summary>
    Task<List<CompromisedRecord>> GetCompromisesForAbductionAsync(string abductionId, ViewerScope viewer, CancellationToken cancellationToken = default);
    /// <summary>Of the given ids, which are currently compromised (badge lookup).</summary>
    Task<HashSet<string>> GetCompromisedTargetIdsAsync(string targetType, IReadOnlyCollection<string> targetIds, CancellationToken cancellationToken = default);
}
