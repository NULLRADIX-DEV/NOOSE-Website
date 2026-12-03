using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Whose real name a viewer may read.</summary>
/// <param name="Regular">Viewer may read real names at all (<see cref="AgentPrincipalExtensions.MayRealNameSee" />).</param>
public readonly record struct RealNameScope(bool Regular)
{
    /// <summary>No real names at all.</summary>
    public static RealNameScope None => default;

    /// <summary>Scope of a signed-in principal.</summary>
    public static RealNameScope For(ClaimsPrincipal user) => new(user.MayRealNameSee());

    /// <summary>Scope from a viewer snapshot.</summary>
    public static RealNameScope For(ViewerScope view) => new(view.MayRealName);

    /// <summary>Whether the real name of an account may be shown.</summary>
    public bool MaySee(string? agentId, OrgUnit unit) => Regular;

    /// <summary>Whether the real name of this agent may be shown.</summary>
    public bool MaySee(Agent agent) => MaySee(agent.Id, DivisionRules.Of(agent));

    /// <summary>The agent's real name when the viewer may read it, else null.</summary>
    public string? Of(Agent? agent)
        => agent is not null && !string.IsNullOrWhiteSpace(agent.RealName) && MaySee(agent) ? agent.RealName : null;

    /// <summary>Real name of an account in a known unit when the viewer may read it, else null.</summary>
    public string? Of(string? agentId, string? realName, OrgUnit unit)
        => !string.IsNullOrWhiteSpace(realName) && MaySee(agentId, unit) ? realName : null;

    /// <summary>Real name from stored columns when the viewer may read it, else null.</summary>
    public string? Of(string? agentId, string? realName, Rank? rank, Division? division, bool isTru, bool isPartner = false)
        => !string.IsNullOrWhiteSpace(realName) && MaySee(agentId, DivisionRules.Of(rank, division, isTru, !isPartner))
            ? realName
            : null;
}
