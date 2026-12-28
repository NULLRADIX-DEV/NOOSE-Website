using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>What one viewer may change on one account; mirrors the guards of the account service.</summary>
public sealed record AccountRights
{
    /// <summary>Ranks on offer, the current one among them; empty when the viewer assigns none.</summary>
    public IReadOnlyList<Rank> Ranks { get; init; } = [];

    public bool Division { get; init; }

    public bool Department { get; init; }

    public bool Administration { get; init; }

    public bool TeamLead { get; init; }

    public bool Admin { get; init; }

    /// <summary>Unit and lead of a partner account.</summary>
    public bool Unit { get; init; }

    /// <summary>Names and badge number.</summary>
    public bool Names { get; init; }

    public bool Affiliation { get; init; }

    public bool Block { get; init; }

    public bool Unblock { get; init; }

    public bool Delete { get; init; }

    /// <summary>Why deleting is refused although the viewer may delete accounts.</summary>
    public string? DeleteRefused { get; init; }

    /// <summary>Anything the sheet of rank and rights could change.</summary>
    public bool Any => Ranks.Count > 0 || Division || Department || Administration || TeamLead || Admin || Unit;

    /// <summary>The rights of a viewer over an account.</summary>
    /// <param name="blacklisted">Accounts whose deletion would lift a recruitment ban.</param>
    public static AccountRights Of(ClaimsPrincipal user, Agent agent, IReadOnlySet<string> blacklisted)
    {
        if (!user.MayWrite() || !user.IsLeadership())
        {
            return new AccountRights();
        }
        var standing = PromotionStanding.Of(user);
        var self = agent.Id == user.GetAgentId();
        var active = agent.Status == AgentStatus.Active;
        var house = agent.PartnerAgency is null;
        var home = Home(agent);
        return new AccountRights
        {
            Ranks = active && house ? RanksFor(standing, home, agent.Rank) : [],
            Division = user.MayDivisionSet() && active && !DivisionRules.Of(agent).IsNone,
            Department = user.MayStaffingWrite() && active && house,
            Administration = house && (AdministrationMembershipRules.MayHold(agent.Rank) || agent.IsHRB),
            TeamLead = house,
            Admin = user.IsAdmin() && !self && house,
            Unit = !house && active,
            Names = true,
            Affiliation = active && !self && (agent.Rank is not { } rank || PromotionRules.MayConvertToPartner(standing, home, rank)),
            Block = !self && agent.Status is not (AgentStatus.Blocked or AgentStatus.Terminated),
            Unblock = agent.Status == AgentStatus.Blocked,
            Delete = !self && !blacklisted.Contains(agent.Id),
            DeleteRefused = !self && blacklisted.Contains(agent.Id) ? "Löschen geht nicht, es würde den Blacklist-Eintrag mit entfernen." : null,
        };
    }

    /// <summary>Ranks the viewer may set, plus the one held.</summary>
    private static IReadOnlyList<Rank> RanksFor(PromotionStanding standing, Division home, Rank? held)
    {
        var allowed = PromotionRules.AssignableRanks(standing, home, held);
        return allowed.Count == 0 ? [] : RankDisplay.All.Where(r => r == held || allowed.Contains(r)).ToList();
    }

    public static Division Home(Agent agent) => DivisionRules.Of(agent).Home ?? Enums.Division.Id;
}
