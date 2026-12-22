using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Authorization;

/// <summary>The claims that decide what an account may read and do, derived from its row.</summary>
/// <remarks>Shared by the login and by checks on accounts that are not signed in, so the two cannot drift apart.</remarks>
public static class AgentAccessClaims
{
    /// <summary>One claim per set field; a missing rank, division, department or agency has none.</summary>
    public static IEnumerable<Claim> Of(Agent agent, IEnumerable<(ClearanceProgram Program, DateTime? ValidUntil)> grants)
    {
        yield return Flag(AgentClaimTypes.IsAdmin, agent.IsAdmin);
        yield return new Claim(AgentClaimTypes.Status, agent.Status.ToString());
        // TRU follows the division, so a row from before the division column reads the same
        var unit = DivisionRules.Of(agent);
        yield return Flag(AgentClaimTypes.IsTRU, DivisionRules.IsTru(unit));
        yield return Flag(AgentClaimTypes.IsHRB, agent.IsHRB);
        yield return Flag(AgentClaimTypes.IsTeamLead, agent.IsTeamLead);
        if (unit.Home is { } home)
        {
            yield return new Claim(AgentClaimTypes.Division, ((int)home).ToString());
        }
        if (agent.Department is { } department)
        {
            yield return new Claim(AgentClaimTypes.Department, ((int)department).ToString());
        }
        if (agent.Rank is { } rank)
        {
            yield return new Claim(AgentClaimTypes.Rank, ((int)rank).ToString());
        }
        if (agent.PartnerAgency is { } agency)
        {
            yield return new Claim(AgentClaimTypes.PartnerAgency, ((int)agency).ToString());
        }
        // expiry rides along
        foreach (var (program, validUntil) in grants)
        {
            yield return new Claim(AgentClaimTypes.Clearance, AgentPrincipalExtensions.ClearanceClaimValue(program, validUntil));
        }
    }

    private static Claim Flag(string type, bool value) => new(type, value ? "true" : "false");
}
