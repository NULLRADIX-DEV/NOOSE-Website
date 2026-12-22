using System.Security.Claims;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Services;

/// <summary>AAP and RAP for single agents, and the list of what an agent holds.</summary>
public interface IClearanceGrantService
{
    /// <summary>Grants the program; a running grant gets the new end and reason.</summary>
    /// <param name="validUntilUtc">End in UTC, null for no end.</param>
    Task GrantAsync(string agentId, ClearanceProgram program, DateTime? validUntilUtc, string? reason,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Ends a running grant at once.</summary>
    Task RevokeAsync(string grantId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Everything the agent holds plus ended grants; empty for a viewer who may not read it.</summary>
    Task<IReadOnlyList<ClearanceHoldingView>> GetForAgentAsync(string agentId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default);

    /// <summary>What several agents hold now, without ended grants; two queries whatever the number.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<ClearanceHoldingView>>> GetForAgentsAsync(
        IReadOnlyCollection<string> agentIds, ClaimsPrincipal viewer, CancellationToken cancellationToken = default);
}
