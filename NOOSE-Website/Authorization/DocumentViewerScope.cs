using System.Security.Claims;

namespace NOOSE_Website.Authorization;

/// <summary>Document read scope: the clearance plus what the taskforce and exclusion layers need.</summary>
/// <param name="Clearance">Clearance of the viewer; the first layer.</param>
/// <param name="IsLeadership">Reads taskforce-internal documents without membership.</param>
/// <param name="IsAdmin">Keeps access despite a per-document exclusion.</param>
/// <param name="MeId">Agent id of the viewer.</param>
public readonly record struct DocumentViewerScope(ClearanceScope Clearance, bool IsLeadership, bool IsAdmin, string? MeId)
{
    /// <summary>Derives the scope from the signed-in agent's claims.</summary>
    public static DocumentViewerScope From(ClaimsPrincipal user)
        => new(ClearanceScope.From(user), user.IsLeadership(), user.IsAdmin(), user.GetAgentId());
}
