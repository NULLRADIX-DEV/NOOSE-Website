using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.LeadDesk;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>What an account may do in words, who may change it and how a change is told before it is saved.</summary>
public sealed class AccountModelTests
{
    private static readonly IReadOnlySet<string> Nobody = new HashSet<string>();

    private static ClaimsPrincipal Viewer(string name) => name switch
    {
        "agent" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.SpecialAgent).AsDivision(Division.Id).Build(),
        "department" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.SpecialAgentInCharge).AsDivision(Division.Id).WithDepartment(Department.Giu).Build(),
        "administration" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.SeniorSpecialAgent).AsDivision(Division.Id).AsHrb().Build(),
        "deputy" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.DeputySectionChief).AsDivision(Division.Id).Build(),
        "director" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.Director).AsDivision(Division.Id).Build(),
        "admin" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.SpecialAgent).AsDivision(Division.Id).AsAdmin().Build(),
        "supervision" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.Director).AsTeamLead().Build(),
        "demo" => ClaimsPrincipalBuilder.Agent("v").WithRank(Rank.Director).AsHrb().AsDemo().Build(),
        _ => ClaimsPrincipalBuilder.Agent("v").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build(),
    };

    private static Agent Account(Rank? rank = Rank.SpecialAgent, Action<Agent>? configure = null)
    {
        var agent = new Agent { Id = "a1", Codename = "Eule", Rank = rank, Division = Division.Id, Status = AgentStatus.Active, DiscordId = "eule" };
        configure?.Invoke(agent);
        return agent;
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("department")]
    [InlineData("administration")]
    [InlineData("supervision")]
    [InlineData("demo")]
    [InlineData("partner")]
    public void Without_leadership_and_write_access_nothing_can_be_changed(string viewer)
    {
        var rights = AccountRights.Of(Viewer(viewer), Account(), Nobody);

        Assert.False(rights.Any);
        Assert.False(rights.Names || rights.Affiliation || rights.Block || rights.Unblock || rights.Delete);
        Assert.Null(rights.DeleteRefused);
    }

    [Theory]
    // rank picker, division, department, admin
    [InlineData("director", true, true, false)]
    [InlineData("admin", true, true, true)]
    [InlineData("deputy", true, false, false)]
    public void Leadership_changes_what_its_rank_allows(string viewer, bool ranks, bool division, bool admin)
    {
        var rights = AccountRights.Of(Viewer(viewer), Account(), Nobody);

        Assert.Equal((ranks, division, admin), (rights.Ranks.Count > 0, rights.Division, rights.Admin));
        Assert.True(rights.Names && rights.Block && rights.Delete);
        // the held rank is always among them
        Assert.Contains(Rank.SpecialAgent, rights.Ranks);
    }

    [Fact]
    public void Nobody_locks_moves_or_deletes_the_own_account()
    {
        var rights = AccountRights.Of(Viewer("admin"), Account(configure: a => a.Id = "v"), Nobody);

        Assert.False(rights.Block || rights.Affiliation || rights.Delete || rights.Admin);
    }

    [Fact]
    public void A_blacklisted_account_cannot_be_deleted_and_the_page_says_why()
    {
        var rights = AccountRights.Of(Viewer("director"), Account(), new HashSet<string> { "a1" });

        Assert.False(rights.Delete);
        Assert.Contains("Blacklist", rights.DeleteRefused, StringComparison.Ordinal);
    }

    [Fact]
    public void A_locked_account_can_only_be_opened_again()
    {
        var rights = AccountRights.Of(Viewer("director"), Account(configure: a => a.Status = AgentStatus.Blocked), Nobody);

        Assert.True(rights.Unblock);
        Assert.False(rights.Block || rights.Affiliation || rights.Division);
        Assert.Empty(rights.Ranks);
    }

    [Fact]
    public void A_partner_account_has_a_unit_and_no_rank()
    {
        var partner = Account(null, a => a.PartnerAgency = PartnerAgency.LSPD);
        var rights = AccountRights.Of(Viewer("director"), partner, Nobody);

        Assert.True(rights.Unit);
        Assert.False(rights.TeamLead || rights.Department || rights.Administration);
        Assert.Empty(rights.Ranks);
        Assert.Contains("LSPD", AccountWords.Sentence(partner), StringComparison.Ordinal);
    }

    public static TheoryData<string, AccountReach> Reaches() => new()
    {
        { "admin", AccountReach.Admin }, { "chef", AccountReach.Leads }, { "agent", AccountReach.Writes }, { "leitung", AccountReach.Reads },
        { "partner", AccountReach.Reads }, { "gesperrt", AccountReach.None },
    };

    [Theory]
    [MemberData(nameof(Reaches))]
    public void The_bars_follow_the_rules_of_the_pages(string kind, AccountReach reach)
    {
        var agent = kind switch
        {
            "admin" => Account(configure: a => a.IsAdmin = true),
            "chef" => Account(Rank.DeputySectionChief),
            "leitung" => Account(configure: a => a.IsTeamLead = true),
            "partner" => Account(null, a => a.PartnerAgency = PartnerAgency.DoJ),
            "gesperrt" => Account(Rank.Director, a => a.Status = AgentStatus.Blocked),
            _ => Account(),
        };

        Assert.Equal(reach, AccountWords.Reach(agent));
        Assert.NotEmpty(AccountWords.Rights(agent));
        // no word without an answer
        Assert.All(AccountWords.Rights(agent), r => Assert.False(string.IsNullOrWhiteSpace(r.Matter) || string.IsNullOrWhiteSpace(r.Answer)));
    }

    [Theory]
    [InlineData(Rank.SectionChief, false)]
    [InlineData(Rank.AssistantDirector, true)]
    public void Only_the_board_is_said_to_read_every_restricted_record(Rank rank, bool all)
    {
        var agent = Account(rank);
        var steps = AccountDraft.Of(Account()).With(rank).Steps(Account(), []);

        Assert.Equal(all, AccountWords.Sentence(agent).Contains("liest auch eingestufte Akten", StringComparison.Ordinal));
        Assert.Contains(AccountWords.Rights(agent), r => r.Matter == "Akten" && r.Answer.StartsWith("Alle", StringComparison.Ordinal) == all);
        Assert.Equal(all, steps.Any(s => s.Text.Contains("alle eingestuften Akten", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_change_is_told_before_it_is_saved()
    {
        var agent = Account(Rank.SpecialAgentInCharge, a => a.Department = Department.Giu);
        var draft = AccountDraft.Of(agent);
        Assert.Empty(draft.Steps(agent, []));

        var risen = draft.With(Rank.DeputySectionChief) with { Admin = true };
        var steps = risen.Steps(agent, []);

        Assert.Equal(new[] { AccountStepKind.Rank, AccountStepKind.Admin }, steps.Select(s => s.Kind));
        Assert.All(steps, s => Assert.True(s.Weighty));
        // the leadership holds no department, and the rank change drops it by itself
        Assert.Null(risen.Department);
    }

    [Fact]
    public void A_department_picked_with_a_rank_travels_with_it()
    {
        var agent = Account(Rank.Trainee);
        var draft = AccountDraft.Of(agent).With(Rank.SpecialAgent);

        Assert.NotNull(draft.Missing(agent, mayDepartment: true));
        Assert.Null(draft.Missing(agent, mayDepartment: false));
        Assert.Equal(AccountStepKind.Rank, Assert.Single((draft with { Department = Department.Doa }).Steps(agent, [])).Kind);
    }

    [Fact]
    public void Every_account_stands_on_exactly_the_page_it_says()
    {
        Agent[] agents =
        [
            Account(), Account(configure: a => a.Status = AgentStatus.Blocked), Account(configure: a => a.IsTeamLead = true),
            Account(null, a => a.PartnerAgency = PartnerAgency.LSPD), Account(configure: a => a.Status = AgentStatus.Terminated),
        ];

        Assert.All(agents, a => Assert.Contains(a, AccountRows.On(AccountRows.TabOf(a), agents)));
        Assert.Equal(new[] { AccountRows.Active, AccountRows.Blocked, AccountRows.TeamLeads, AccountRows.Partners, AccountRows.Dismissed }, agents.Select(AccountRows.TabOf));
    }

    [Fact]
    public void A_real_name_is_neither_shown_nor_found_by_who_may_not_read_it()
    {
        var agent = Account(configure: a => a.RealName = "Mira Okafor");
        var open = RealNameScope.For(Viewer("director"));
        var covered = RealNameScope.For(Viewer("supervision"));

        Assert.True(AccountRows.Found(agent, "okafor", open));
        Assert.False(AccountRows.Found(agent, "okafor", covered));
        Assert.DoesNotContain("Okafor", AccountRows.View(agent, "name", covered, null, null).Preview.ToAttribute(), StringComparison.Ordinal);
        Assert.DoesNotContain(AccountRows.Facts(agent, covered, null), f => f.Value == "Mira Okafor");
        Assert.Contains(AccountRows.Facts(agent, open, null), f => f.Value == "Mira Okafor");
    }
}
