using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The two viewers most visibility tests compare.</summary>
public static class TestScopes
{
    /// <summary>Board: sees every level.</summary>
    public static ViewerScope Leader { get; } = ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    /// <summary>Field agent without any grant or department.</summary>
    public static ViewerScope Junior { get; } = ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.SpecialAgent).Build());

    /// <summary>A partner account of this agency.</summary>
    public static ViewerScope Partner(PartnerAgency agency) => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("partner").AsPartner(agency, PartnerRank.Member).Build());

    /// <summary>The Board member with this id.</summary>
    public static ViewerScope Board(string id) => ViewerScope.From(ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Director).Build());

    /// <summary>The field agent with this id.</summary>
    public static ViewerScope Field(string id) => ViewerScope.From(ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).Build());
}
