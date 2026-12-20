using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Tests.Infrastructure;
using Xunit;

namespace NOOSE_Website.Tests.Authorization;

public class DocumentViewerScopeTests
{
    [Fact]
    public void From_admin_mapsLeadershipAndAdmin()
    {
        var user = ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee).AsAdmin();
        var scope = DocumentViewerScope.From(user);

        Assert.True(scope.IsLeadership);
        Assert.True(scope.IsAdmin);
        Assert.True(scope.Clearance.SeesAll);
    }

    [Fact]
    public void From_leadershipByRank_isLeadershipButNotAdmin()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.SectionChief));

        Assert.True(scope.IsLeadership);
        Assert.False(scope.IsAdmin);
        Assert.False(scope.Clearance.SeesAll);
    }

    [Fact]
    public void From_onlyReader_seesAllButNotLeadershipNorAdmin()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee).AsTeamLead());

        Assert.True(scope.Clearance.SeesAll);
        Assert.False(scope.IsLeadership);
        Assert.False(scope.IsAdmin);
    }

    [Fact]
    public void From_plainAgent_noLayerFlags()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee));

        Assert.False(scope.IsLeadership);
        Assert.False(scope.IsAdmin);
        Assert.False(scope.Clearance.SeesAll);
        Assert.True(scope.Clearance.IsInternal);
    }

    [Fact]
    public void From_carriesTheClearanceOfTheSameUser()
    {
        var user = ClaimsPrincipalBuilder.Agent("agent-7").WithRank(Rank.SpecialAgent)
            .WithDepartment(Department.Giu).AsHrb();

        var scope = DocumentViewerScope.From(user);
        var clearance = ClearanceScope.From(user);

        Assert.Equal(clearance.SeesAll, scope.Clearance.SeesAll);
        Assert.Equal(clearance.IsInternal, scope.Clearance.IsInternal);
        Assert.Equal(clearance.HasRap, scope.Clearance.HasRap);
        Assert.Equal(clearance.HasAap, scope.Clearance.HasAap);
        Assert.Equal(clearance.Department, scope.Clearance.Department);
        Assert.Equal(clearance.MeId, scope.Clearance.MeId);
    }

    [Fact]
    public void From_grantRidesInTheClearance()
    {
        var user = ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent)
            .WithGrant(ClearanceProgram.Rap, DateTime.UtcNow.AddDays(3));

        Assert.True(DocumentViewerScope.From(user).Clearance.CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public void From_partner_clearanceSeesOnlyOpen()
    {
        var user = ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member);
        var scope = DocumentViewerScope.From(user);

        Assert.True(scope.Clearance.CanSee(DocumentClassification.None));
        Assert.False(scope.Clearance.CanSee(DocumentClassification.Fap));
        Assert.False(scope.Clearance.CanSee(DocumentClassification.Leadership));
    }

    [Fact]
    public void From_malformedRankClaim_isNotLeadership()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Agent().Raw(AgentClaimTypes.Rank, "not-a-number"));

        Assert.False(scope.IsLeadership);
        Assert.False(scope.Clearance.SeesAll);
    }

    [Fact]
    public void From_capturesAgentIdAsMeId()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-42"));

        Assert.Equal("agent-42", scope.MeId);
    }

    [Fact]
    public void From_anonymous_meIdIsNull()
    {
        var scope = DocumentViewerScope.From(ClaimsPrincipalBuilder.Anonymous());

        Assert.Null(scope.MeId);
        Assert.False(scope.Clearance.CanSee(DocumentClassification.Fap));
    }
}
