using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Authorization;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who may report, read, delete and hear about a firearm-use entry, and the policy twin of the report guard.</summary>
public class FirearmUseRulesTests
{
    private static ClaimsPrincipalBuilder Agent(string id, Rank rank) => ClaimsPrincipalBuilder.Agent(id).WithRank(rank);

    // ---- the reason ----

    [Fact]
    public void CleanReason_TrimsAndKeepsTheText()
        => Assert.Equal("Warnschuss", FirearmUseRules.CleanReason("  Warnschuss \n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    public void CleanReason_RefusesAnEmptyText(string? reason)
        => Assert.Throws<InvalidOperationException>(() => FirearmUseRules.CleanReason(reason));

    [Fact]
    public void CleanReason_TheLimitIsTheColumnWidth()
    {
        Assert.Equal(1000, FirearmUseRules.MaxReasonLength);
        Assert.Equal(1000, FirearmUseRules.CleanReason(new string('x', 1000)).Length);
        Assert.Throws<InvalidOperationException>(() => FirearmUseRules.CleanReason(new string('x', 1001)));
    }

    // ---- reading ----

    [Fact]
    public void MayRead_OwnFileForAnyInHouseAgent()
        => Assert.True(FirearmUseRules.MayRead(Agent("a1", Rank.Trainee).Build(), "a1"));

    [Fact]
    public void MayRead_AnotherFileOnlyWithTheLeadershipReadOrSupervision()
    {
        Assert.False(FirearmUseRules.MayRead(Agent("a2", Rank.SeniorSpecialAgent).Build(), "a1"));
        Assert.True(FirearmUseRules.MayRead(Agent("a2", Rank.SectionChief).Build(), "a1"));
        Assert.True(FirearmUseRules.MayRead(Agent("a2", Rank.Trainee).AsAdmin().Build(), "a1"));
        Assert.True(FirearmUseRules.MayRead(ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build(), "a1"));
    }

    [Fact]
    public void MayRead_NeverAPartnerACitizenOrAnApplicant_EvenForTheirOwnId()
    {
        Assert.False(FirearmUseRules.MayRead(
            Agent("p1", Rank.Director).AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build(), "p1"));
        Assert.False(FirearmUseRules.MayRead(
            ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Civilian).Build(), "c1"));
        Assert.False(FirearmUseRules.MayRead(
            ClaimsPrincipalBuilder.Agent("b1").WithStatus(AgentStatus.Applicant).Build(), "b1"));
        Assert.False(FirearmUseRules.MayRead(ClaimsPrincipalBuilder.Anonymous(), "a1"));
    }

    // ---- deleting ----

    [Fact]
    public void MayDelete_LeadershipWithWriteAccess_ForSomeoneElsesReport()
    {
        Assert.True(FirearmUseRules.MayDelete(Agent("l1", Rank.SectionChief).Build(), "a1"));
        Assert.True(FirearmUseRules.MayDelete(Agent("l1", Rank.Director).Build(), "a1"));
        Assert.True(FirearmUseRules.MayDelete(Agent("l1", Rank.Trainee).AsAdmin().Build(), "a1"));
    }

    [Fact]
    public void MayDelete_NeverTheOwnReport_AdminIncluded()
    {
        Assert.False(FirearmUseRules.MayDelete(Agent("l1", Rank.Director).Build(), "l1"));
        Assert.False(FirearmUseRules.MayDelete(Agent("l1", Rank.Trainee).AsAdmin().Build(), "l1"));
    }

    [Fact]
    public void MayDelete_NotBelowTheLeadership_NotForSupervisionDemoOrPartner()
    {
        Assert.False(FirearmUseRules.MayDelete(Agent("a2", Rank.SeniorSpecialAgent).Build(), "a1"));
        Assert.False(FirearmUseRules.MayDelete(ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build(), "a1"));
        Assert.False(FirearmUseRules.MayDelete(Agent("l1", Rank.Director).AsDemo().Build(), "a1"));
        Assert.False(FirearmUseRules.MayDelete(
            Agent("l1", Rank.Director).AsPartner(PartnerAgency.LSMD, PartnerRank.Chief).Build(), "a1"));
    }

    // ---- the bell ----

    /// <summary>The recipient's unit is derived from rank and home.</summary>
    private static bool Hears(Rank rank, Division? home, Department? department, Division? reporterHome, Department? reporterDepartment)
        => FirearmUseRules.Notifies(rank, DivisionRules.Of(rank, home, isTru: false), department, reporterHome, reporterDepartment);

    [Theory]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void Notifies_TheBoardWhateverTheReportersDivisionAndDepartment(Rank rank)
    {
        Assert.True(Hears(rank, Division.Id, null, Division.Hrt, Department.Giu));
        Assert.True(Hears(rank, Division.Id, Department.Doa, Division.Hrt, Department.Giu));
        Assert.True(Hears(rank, Division.Id, null, null, null));
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    public void Notifies_TheLeadershipOfTheReportersDivision(Rank rank)
    {
        Assert.True(Hears(rank, Division.Id, null, Division.Id, null));
        Assert.True(Hears(rank, Division.Hrt, Department.Doa, Division.Hrt, Department.Giu));
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    public void Notifies_NotTheLeadershipOfAnotherDivision(Rank rank)
    {
        Assert.False(Hears(rank, Division.Id, null, Division.Hrt, null));
        Assert.False(Hears(rank, Division.Hrt, null, Division.Id, null));
    }

    /// <summary>A department lead is not division leadership.</summary>
    [Theory]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void Notifies_ADepartmentLeadOfTheSameDivisionButAnotherDepartmentHearsNothing(Rank rank)
    {
        Assert.False(Hears(rank, Division.Id, Department.Doa, Division.Id, Department.Giu));
        Assert.False(Hears(rank, Division.Id, null, Division.Id, Department.Giu));
        Assert.False(Hears(rank, Division.Id, null, Division.Id, null));
    }

    [Theory]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void Notifies_TheDepartmentLeadsOfTheReportersDepartmentAcrossDivisions(Rank rank)
    {
        Assert.True(Hears(rank, Division.Id, Department.Giu, Division.Hrt, Department.Giu));
        Assert.True(Hears(rank, Division.Hrt, Department.Ciu, Division.Id, Department.Ciu));
        Assert.True(Hears(rank, Division.Id, Department.Giu, Division.Id, Department.Giu));
    }

    [Theory]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void Notifies_NotTheDepartmentLeadsOfAnotherDepartment(Rank rank)
    {
        Assert.False(Hears(rank, Division.Hrt, Department.Doa, Division.Hrt, Department.Giu));
        Assert.False(Hears(rank, Division.Id, Department.Ciu, Division.Hrt, Department.Giu));
    }

    [Fact]
    public void Notifies_NotALeadWithoutADepartment()
        => Assert.False(Hears(Rank.SpecialAgentInCharge, Division.Id, null, Division.Id, Department.Giu));

    /// <summary>The department reaches its leads only.</summary>
    [Theory]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    public void Notifies_TheDepartmentAloneDoesNotReachAnyoneButItsLeads(Rank rank)
        => Assert.False(Hears(rank, Division.Hrt, Department.Giu, Division.Id, Department.Giu));

    [Fact]
    public void Notifies_NobodyBelowTheBoardWhenTheReporterHasNoHomeAndNoDepartment()
    {
        Assert.False(Hears(Rank.SectionChief, Division.Id, Department.Giu, null, null));
        Assert.False(Hears(Rank.SpecialAgentInCharge, Division.Id, Department.Giu, null, null));
    }

    [Fact]
    public void NotifyFloor_StaysTheAssistantSpecialAgentInCharge()
        => Assert.Equal(Rank.AssistantSpecialAgentInCharge, FirearmUseRules.NotifyFloor);

    // ---- the page: leadership section, never a partner ----

    [Fact]
    public void TheNavEntry_SitsInTheLeadershipSection_WithTheOverviewRoute()
    {
        var entry = NavCatalog.ByKey("schusswaffengebrauch");

        Assert.NotNull(entry);
        Assert.Equal("/schusswaffengebrauch", entry.Route);
        Assert.Equal(NavSection.VerwaltungFuehrung, entry.Section);
        Assert.Equal(Policies.LeadershipPage, NavSectionPolicy.For(entry.Section));
        Assert.Equal(entry.Key, NavCatalog.ByRoute("/schusswaffengebrauch")?.Key);
    }

    [Fact]
    public void ThePageAndItsFiltersAreBlockedForEveryPartnerFeature()
    {
        var everything = Enum.GetValues<PartnerFeature>().Aggregate(PartnerFeature.None, (all, f) => all | f);

        Assert.False(PartnerRoutes.IsAllowed("schusswaffengebrauch", everything));
        Assert.False(PartnerRoutes.IsAllowed("schusswaffengebrauch?ag=a1", everything));
    }

    // ---- the policy twin of Permission.RequireFirearmUseReport ----

    private static async Task<bool> PolicyAllowsAsync(ClaimsPrincipal user)
    {
        await using var provider = new ServiceCollection().AddLogging().AddNooseAuthorization().BuildServiceProvider();
        var result = await provider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(user, Policies.FirearmUseReport);
        return result.Succeeded;
    }

    private static bool GuardAllows(ClaimsPrincipal user)
    {
        try
        {
            Permission.RequireFirearmUseReport(user);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [Fact]
    public async Task Policy_AndGuardAgree_ForEveryKindOfAccount()
    {
        var principals = new Dictionary<string, ClaimsPrincipal>
        {
            ["trainee"] = Agent("a1", Rank.Trainee).Build(),
            ["director"] = Agent("a1", Rank.Director).Build(),
            ["admin"] = Agent("a1", Rank.SpecialAgent).AsAdmin().Build(),
            ["supervision"] = ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build(),
            ["demo"] = DemoIdentity.BuildPrincipal(),
            ["partner"] = Agent("p1", Rank.Trainee).AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(),
            ["citizen"] = ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Civilian).Build(),
            ["pending"] = ClaimsPrincipalBuilder.Agent("w1").WithStatus(AgentStatus.Pending).Build(),
            ["anonymous"] = ClaimsPrincipalBuilder.Anonymous(),
        };

        foreach (var (name, user) in principals)
        {
            Assert.True(GuardAllows(user) == await PolicyAllowsAsync(user), $"Guard und Policy weichen ab bei: {name}");
        }
    }


    [Fact]
    public async Task A_hidden_team_lead_with_the_admin_flag_may_not_report()
    {
        var user = ClaimsPrincipalBuilder.Agent("tl").WithRank(Rank.Director).AsTeamLead().AsAdmin().Build();

        Assert.False(user.MayReportFirearmUse());
        Assert.False(GuardAllows(user));
        Assert.False(await PolicyAllowsAsync(user));
    }
    [Fact]
    public async Task Policy_AdmitsInHouseWritersOnly()
    {
        Assert.True(await PolicyAllowsAsync(Agent("a1", Rank.Trainee).Build()));
        Assert.True(await PolicyAllowsAsync(Agent("a1", Rank.Director).Build()));
        // WriteAccess alone would admit a citizen, who carries neither a rank nor an agent status
        Assert.False(await PolicyAllowsAsync(ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Civilian).Build()));
        Assert.False(await PolicyAllowsAsync(ClaimsPrincipalBuilder.Agent("tl").AsTeamLead().Build()));
        Assert.False(await PolicyAllowsAsync(DemoIdentity.BuildPrincipal()));
    }
}
