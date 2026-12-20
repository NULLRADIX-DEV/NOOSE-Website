using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using Xunit;

namespace NOOSE_Website.Tests.Services;

public sealed class ViewerScopeTests
{
    // Builds a ViewerScope directly to isolate CanSee/derived-property behaviour from the From() factory.
    private static ViewerScope Scope(
        bool mayClassifiedRead = false,
        bool mayAllTaskforces = false,
        string? meId = null,
        PartnerAgency? partnerAgency = null,
        bool isTru = false,
        bool isHrb = false,
        bool isLeadership = false,
        bool mayAgenda = false,
        bool isAdministrationMember = false)
        => new(mayClassifiedRead, mayAllTaskforces, meId, partnerAgency, isTru, isHrb, isLeadership, mayAgenda,
            IsAdministrationMember: isAdministrationMember);

    // ---- CanSee: delegates to the clearance ----

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, false)]
    public void CanSee_HandBuiltScope_SeesOnlyOpen(bool mayClassifiedRead, bool isTru, bool isHrb)
    {
        // flags open nothing
        var scope = Scope(mayClassifiedRead: mayClassifiedRead, isTru: isTru, isHrb: isHrb, isLeadership: true);
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, scope.CanSee(level));
            Assert.Equal(level == DocumentClassification.None, scope.CanSee(level, onSapList: true));
        }
    }

    public static TheoryData<string> Principals() => new() { "sa", "tru", "hrb", "giu", "ad", "admin", "partner" };

    private static System.Security.Claims.ClaimsPrincipal Principal(string name)
    {
        var sa = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent);
        return name switch
        {
            "sa" => sa,
            "tru" => sa.AsTru(),
            "hrb" => sa.AsHrb(),
            "giu" => sa.WithDepartment(Department.Giu),
            "ad" => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.AssistantDirector),
            "admin" => sa.AsAdmin(),
            _ => ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.LSPD, PartnerRank.Member),
        };
    }

    [Theory]
    [MemberData(nameof(Principals))]
    public void CanSee_FromPrincipal_AgreesWithTheClearanceScope(string name)
    {
        var user = Principal(name);
        var scope = ViewerScope.From(user);
        var clearance = ClearanceScope.From(user);

        Assert.Equal(clearance, scope.Clearance);
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(clearance.CanSee(level), scope.CanSee(level));
            Assert.Equal(clearance.CanSee(level, onSapList: true), scope.CanSee(level, onSapList: true));
        }
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-1)]
    public void CanSee_UnknownLevel_ReturnsFalse(int raw)
    {
        // even sees-all
        var scope = ViewerScope.From(Principal("admin"));
        Assert.False(scope.CanSee((DocumentClassification)raw));
    }

    // ---- IsPartner derived property ----

    [Fact]
    public void IsPartner_NullAgency_False()
    {
        var scope = Scope(partnerAgency: null);
        Assert.False(scope.IsPartner);
    }

    [Theory]
    [InlineData(PartnerAgency.DoJ)]
    [InlineData(PartnerAgency.LSPD)]
    [InlineData(PartnerAgency.LSMD)]
    public void IsPartner_WithAgency_True(PartnerAgency agency)
    {
        var scope = Scope(partnerAgency: agency);
        Assert.True(scope.IsPartner);
    }

    // ---- MayRecruiting derived property: IsAdministrationMember ----

    [Theory]
    [InlineData(false, false, true, true)]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, false, false)]
    public void MayRecruiting_AdministrationMemberOnly(bool isLeadership, bool isHrb, bool isAdministrationMember,
        bool expected)
    {
        var scope = Scope(isLeadership: isLeadership, isHrb: isHrb, isAdministrationMember: isAdministrationMember);
        Assert.Equal(expected, scope.MayRecruiting);
    }

    // ---- From(principal) factory ----

    [Fact]
    public void From_Anonymous_AllDefaults()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Anonymous());

        Assert.False(scope.MayClassifiedRead);
        Assert.False(scope.MayAllTaskforces);
        Assert.Null(scope.MeId);
        Assert.Null(scope.PartnerAgency);
        Assert.False(scope.IsTru);
        Assert.False(scope.IsHrb);
        Assert.False(scope.IsLeadership);
        Assert.False(scope.MayAgenda);
        Assert.False(scope.IsPartner);
        Assert.False(scope.MayRecruiting);
    }

    [Fact]
    public void From_ActiveAgentWithoutRank_SetsOnlyMeId()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-7").WithRank(Rank.Trainee));

        Assert.Equal("agent-7", scope.MeId);
        Assert.False(scope.MayClassifiedRead);
        Assert.False(scope.MayAllTaskforces);
        Assert.False(scope.IsLeadership);
        Assert.False(scope.MayAgenda);
        Assert.False(scope.IsTru);
        Assert.False(scope.IsHrb);
        Assert.Null(scope.PartnerAgency);
    }

    [Fact]
    public void From_CustomId_MapsMeId()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-99"));
        Assert.Equal("agent-99", scope.MeId);
    }

    [Fact]
    public void From_LeadershipRank_SetsClassifiedTaskforcesLeadershipAndAgenda()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.SectionChief));

        Assert.True(scope.MayClassifiedRead);
        Assert.True(scope.MayAllTaskforces);
        Assert.True(scope.IsLeadership);
        Assert.True(scope.MayAgenda);
        Assert.False(scope.IsTru);
        Assert.False(scope.IsHrb);
        Assert.False(scope.IsPartner);
        // no HRB flag
        Assert.False(scope.MayRecruiting);
    }

    [Theory]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.Director)]
    public void From_Board_MayRecruitWithoutHrb(Rank rank)
        => Assert.True(ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(rank)).MayRecruiting);

    [Fact]
    public void From_Admin_MayRecruit()
        => Assert.True(ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee).AsAdmin()).MayRecruiting);

    [Fact]
    public void From_Admin_SetsLeadershipAndClassified()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().AsAdmin());

        Assert.True(scope.MayClassifiedRead);
        Assert.True(scope.MayAllTaskforces);
        Assert.True(scope.IsLeadership);
        Assert.True(scope.MayAgenda);
    }

    [Fact]
    public void From_OnlyReader_ReadsClassifiedButNotLeadership()
    {
        // TeamLead without admin = read-only supervision: reads everything, is not leadership.
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().AsTeamLead());

        Assert.True(scope.MayClassifiedRead);
        Assert.True(scope.MayAllTaskforces);
        Assert.False(scope.IsLeadership);
        Assert.True(scope.MayAgenda);
        Assert.False(scope.IsTru);
        Assert.False(scope.IsHrb);
        Assert.False(scope.MayRecruiting);
    }

    [Fact]
    public void From_SeniorSpecialAgent_MayAgendaWithoutClassifiedOrLeadership()
    {
        // Senior rank meets highest-classification (>=3) so MayAgenda is set, but not leadership (>=4).
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.SeniorSpecialAgent));

        Assert.True(scope.MayAgenda);
        Assert.False(scope.MayClassifiedRead);
        Assert.False(scope.IsLeadership);
        Assert.False(scope.MayAllTaskforces);
    }

    [Fact]
    public void From_Tru_SetsIsTruAndSeesTruDocs()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee).AsTru());

        Assert.True(scope.IsTru);
        Assert.False(scope.IsHrb);
        Assert.False(scope.MayClassifiedRead);
        Assert.True(scope.CanSee(DocumentClassification.Tru));
        Assert.False(scope.CanSee(DocumentClassification.Hrb));
        Assert.False(scope.CanSee(DocumentClassification.Leadership));
    }

    [Fact]
    public void From_Hrb_SetsIsHrbAndRecruiting()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee).AsHrb());

        Assert.True(scope.IsHrb);
        Assert.False(scope.IsTru);
        Assert.True(scope.MayRecruiting);
        Assert.True(scope.CanSee(DocumentClassification.Hrb));
        Assert.False(scope.CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public void From_Partner_SetsPartnerAgencyAndIsPartner()
    {
        var scope = ViewerScope.From(
            ClaimsPrincipalBuilder.Agent("partner-1").AsPartner(PartnerAgency.LSPD, PartnerRank.Member));

        Assert.Equal(PartnerAgency.LSPD, scope.PartnerAgency);
        Assert.True(scope.IsPartner);
        Assert.Equal("partner-1", scope.MeId);
        Assert.False(scope.MayClassifiedRead);
        Assert.False(scope.IsLeadership);
        Assert.False(scope.MayAgenda);
    }
}
