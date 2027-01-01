using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Who gets which page and which section of a personnel file; what is hidden is not reachable either.</summary>
public sealed class StaffAccessTests
{
    private const string Target = "ziel";

    private static readonly string[] Common =
    [
        StaffRecord.Ranks, StaffRecord.Promotions, StaffRecord.Modules, StaffRecord.Look, StaffRecord.Notes, StaffRecord.Awards, StaffRecord.Badges,
        StaffRecord.Abductions,
    ];

    private static readonly string[] Supply = [StaffRecord.Financing, StaffRecord.Food, StaffRecord.Quota];

    private static Agent File(Action<Agent>? configure = null) => Seed.Agent(Target, Rank.SpecialAgent, configure: a =>
    {
        a.Codename = "Habicht";
        a.RealName = "Vera Muster";
        a.Division = Division.Id;
        a.Department = Department.Giu;
        configure?.Invoke(a);
    });

    private static ClaimsPrincipal Ordinary(string id = "ich") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).AsDivision(Division.Id).Build();

    private static ClaimsPrincipal DepartmentLead => ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.SpecialAgentInCharge).AsDivision(Division.Id).Build();

    private static ClaimsPrincipal Administration => ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.SeniorSpecialAgent).AsDivision(Division.Id).AsHrb().Build();

    private static ClaimsPrincipal Leadership => ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.DeputySectionChief).AsDivision(Division.Id).Build();

    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("ich").WithRank(Rank.SpecialAgent).AsTeamLead().Build();

    private static ClaimsPrincipal Partner => ClaimsPrincipalBuilder.Agent("ich").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static string[] Offered(ClaimsPrincipal viewer, Agent? agent = null)
        => StaffRecord.Sections(agent ?? File(), StaffAccess.Of(viewer, Target))
            .Select(l => l.Slug)
            .Where(s => s is not (OrgSections.List or OrgSections.Overview))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static string[] Sorted(params IEnumerable<string>[] slugs) => slugs.SelectMany(s => s).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void The_look_is_set_by_the_agent_and_the_personnel_office()
    {
        Assert.True(StaffRights.Of(Ordinary(Target), File()).Look);
        Assert.True(StaffRights.Of(Administration, File()).Look);
        Assert.True(StaffRights.Of(Leadership, File()).Look);
        Assert.False(StaffRights.Of(Ordinary(), File()).Look);
        Assert.False(StaffRights.Of(Supervision, File()).Look);
        Assert.False(StaffRights.Of(Partner, File()).Look);
    }

    [Fact]
    public void An_ordinary_agent_reads_the_open_part_of_another_file()
        => Assert.Equal(Sorted(Common), Offered(Ordinary()));

    [Fact]
    public void A_department_lead_reads_no_more()
        => Assert.Equal(Sorted(Common), Offered(DepartmentLead));

    [Fact]
    public void Ones_own_file_shows_what_concerns_oneself()
        => Assert.Equal(Sorted(Common, Supply, [StaffRecord.Evaluations, StaffRecord.FirearmUse, StaffRecord.Clearances, StaffRecord.Administration]),
            Offered(Ordinary(Target)));

    [Fact]
    public void The_Administration_reads_the_personnel_side_but_no_budget()
        => Assert.Equal(Sorted(Common,
            [
                StaffRecord.Evaluations, StaffRecord.FirearmUse, StaffRecord.Clearances, StaffRecord.Administration, StaffRecord.Tests,
                StaffRecord.Supervision, StaffRecord.Comments,
            ]), Offered(Administration));

    [Fact]
    public void Leadership_reads_everything_but_the_workspace_of_the_Administration()
    {
        Assert.Equal(Sorted(Common, Supply,
            [StaffRecord.Evaluations, StaffRecord.FirearmUse, StaffRecord.Administration, StaffRecord.Supervision, StaffRecord.Comments]), Offered(Leadership));

        var access = StaffAccess.Of(Leadership, Target);
        Assert.False(access.Administration);
        Assert.True(access.Transfers);
        Assert.Equal("Versetzungen", StaffRecord.Sections(File(), access).Single(l => l.Slug == StaffRecord.Administration).Name);
    }

    [Fact]
    public void Supervision_reads_all_and_changes_nothing()
    {
        Assert.Equal(Sorted(Common, Supply,
            [
                StaffRecord.Evaluations, StaffRecord.FirearmUse, StaffRecord.Clearances, StaffRecord.Administration, StaffRecord.Tests,
                StaffRecord.Supervision, StaffRecord.Comments,
            ]), Offered(Supervision));

        var rights = StaffRights.Of(Supervision, File());
        Assert.Equal(new StaffRights(false, false, false, false, false, false, false, false, false, false, false, false, false), rights);
        Assert.Null(RealNameScope.For(Supervision).Of(File()));
    }

    [Fact]
    public void A_partner_gets_neither_a_page_nor_a_section()
    {
        Assert.Empty(StaffRecord.Sections(File(), StaffAccess.Of(Partner, Target)));
        Assert.Equal(StaffAccess.None, StaffAccess.Of(Partner, Target));
        Assert.Empty(StaffPages.Pages(StaffPages.Agents, Partner));
        Assert.All(StaffPages.Tabs, tab => Assert.False(StaffPages.Offered(tab, Partner)));
    }

    [Fact]
    public void A_team_lead_account_has_no_budget_to_show()
        => Assert.DoesNotContain(Offered(Leadership, File(a => a.IsTeamLead = true)), slug => Supply.Contains(slug));

    [Theory]
    [InlineData(StaffRecord.Supervision)]
    [InlineData(StaffRecord.Comments)]
    [InlineData(StaffRecord.Evaluations)]
    [InlineData(StaffRecord.Clearances)]
    [InlineData(StaffRecord.Administration)]
    [InlineData(StaffRecord.FirearmUse)]
    [InlineData(StaffRecord.Financing)]
    [InlineData(StaffRecord.Tests)]
    [InlineData("gibt-es-nicht")]
    public void A_hidden_section_gives_the_overview_by_address(string tab)
        => Assert.Equal(OrgSections.Overview, StaffRecord.Find(StaffRecord.Sections(File(), StaffAccess.Of(Ordinary(), Target)), tab).Slug);

    [Fact]
    public void The_Administration_gets_the_dismissed_without_the_radar()
    {
        Assert.Equal(StaffPages.Dismissed, StaffPages.Known(StaffPages.Dismissed, Administration));
        Assert.Equal(StaffPages.Agents, StaffPages.Known(StaffPages.Inactive, Administration));
        Assert.Contains(StaffPages.Pages(StaffPages.Agents, Administration), p => p.Slug == StaffPages.Dismissed);
        Assert.DoesNotContain(StaffPages.Pages(StaffPages.Agents, Administration), p => p.Slug == StaffPages.Inactive);
    }

    [Fact]
    public void Dismissed_and_silent_agents_stay_with_who_reads_personnel_matters()
    {
        Assert.All(new[] { Ordinary(), DepartmentLead }, viewer =>
        {
            Assert.Equal(StaffPages.Agents, StaffPages.Known(StaffPages.Dismissed, viewer));
            Assert.Equal(StaffPages.Agents, StaffPages.Known(StaffPages.Inactive, viewer));
        });
        Assert.Equal(StaffPages.Inactive, StaffPages.Known(StaffPages.Inactive, Leadership));
        Assert.Equal(StaffPages.Dismissed, StaffPages.Known(StaffPages.Dismissed, Supervision));
        Assert.Equal(StaffPages.Agents, StaffPages.Known(StaffPages.Inactive, Supervision));
        Assert.Equal(StaffPages.Agents, StaffPages.Known("gibt-es-nicht", Leadership));
    }

    [Fact]
    public void The_policy_map_guards_the_same_pages()
    {
        Assert.Equal(StaffPages.Tabs, MergedPageSections.Personnel);
        var guarded = SectionPolicies.ByRoute[StaffPages.Address];
        Assert.Equal(new[] { StaffPages.Ranking, StaffPages.Dismissed, StaffPages.Inactive }, guarded.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Policies.LeadershipPage, guarded[StaffPages.Inactive]);
        Assert.Equal(Policies.PersonnelReadPage, guarded[StaffPages.Dismissed]);
        Assert.Equal(Policies.InternalAgent, guarded[StaffPages.Ranking]);
    }

    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static StaffRecordData Told => new()
    {
        Loaded = true,
        Evaluations = [new AgentEvaluation { AgentId = Target, Title = "Beurteilung", Grade = EvaluationGrade.Poor, EntryDate = Now.AddDays(-60), AuthorName = "Falke" }],
        Block = "Die letzte Beurteilung ist mangelhaft.",
    };

    [Fact]
    public void An_evaluation_is_never_mentioned_to_who_may_not_read_it()
    {
        var access = StaffAccess.Of(Ordinary(), Target);
        var agent = File();
        var links = StaffRecord.Sections(agent, access);

        Assert.DoesNotContain(StaffRecord.Urgent(agent, access, Told, Now), l => l.Title.Contains("Beurteilung", StringComparison.Ordinal));
        Assert.DoesNotContain(StaffRecord.Course(access, Told), e => e.Title.Contains("Beurteilt", StringComparison.Ordinal));
        Assert.All(StaffRecord.Chapters(agent, access, Told, links),
            c => Assert.DoesNotContain(c.Entries ?? [], e => $"{e.Title} {e.Sub} {e.More}".Contains("mangelhaft", StringComparison.Ordinal)));

        var leadership = StaffAccess.Of(Leadership, Target);
        Assert.Contains(StaffRecord.Urgent(agent, leadership, Told, Now), l => l.Title == "Eine Beurteilung ist fällig");
        Assert.Contains(StaffRecord.Course(leadership, Told), e => e.Title == "Beurteilt mit mangelhaft");
    }

    [Fact]
    public void A_real_name_stands_only_where_the_viewer_may_see_it()
    {
        var trainee = ClaimsPrincipalBuilder.Agent("neu").WithRank(Rank.Trainee).AsDivision(Division.Id).Build();
        var agent = File(a => a.DiscordUsername = "vera.m");

        Assert.Contains(StaffRecord.Facts(agent, StaffAccess.Of(Ordinary(), Target), RealNameScope.For(Ordinary()), Told), f => f.Value == "Vera Muster");
        foreach (var viewer in new[] { trainee, Supervision })
        {
            var names = RealNameScope.For(viewer);
            var facts = StaffRecord.Facts(agent, StaffAccess.Of(viewer, Target), names, Told);
            Assert.DoesNotContain(facts, f => f.Value is "Vera Muster" or "vera.m");
            Assert.DoesNotContain(StaffRows.View(agent, StaffRows.ByRank, names, null).Preview.Facts, f => f.Value == "Vera Muster");
            Assert.DoesNotContain(StaffRows.Card(agent, PersonnelBoardGrouping.Rank, names, true, null).Lines, l => l.Contains("Muster", StringComparison.Ordinal));
            Assert.False(StaffRows.Found(agent, "Muster", names));
        }
        Assert.True(StaffRows.Found(agent, "muster", RealNameScope.For(Ordinary())));
    }

    [Fact]
    public void Onboarding_is_told_only_to_who_looks_after_new_agents()
    {
        var data = Told with { FirstSteps = (2, 6) };
        Assert.Contains(StaffRecord.Facts(File(), StaffAccess.Of(Administration, Target), default, data), f => f.Value == "2 von 6");
        Assert.DoesNotContain(StaffRecord.Facts(File(), StaffAccess.Of(Leadership, Target), default, data), f => f.Value == "2 von 6");
    }

    // ---------- actions ----------

    [Fact]
    public void Nobody_dismisses_hands_over_or_honours_oneself()
    {
        var self = ClaimsPrincipalBuilder.Agent(Target).WithRank(Rank.Director).Build();
        var rights = StaffRights.Of(self, File());

        Assert.False(rights.Dismiss);
        Assert.False(rights.HandOver);
        Assert.False(rights.Award);
        Assert.False(rights.Propose);
    }

    [Fact]
    public void A_dismissed_agent_is_taken_back_not_dismissed_again()
    {
        var rights = StaffRights.Of(Leadership, File(a => a.Status = AgentStatus.Terminated));

        Assert.True(rights.Reinstate);
        Assert.True(rights.HandOver);
        Assert.False(rights.Dismiss);
        Assert.False(rights.Promote);
        Assert.False(rights.Award);
    }

    [Fact]
    public void Partner_access_ends_only_for_an_active_partner()
    {
        Assert.True(StaffRights.Of(Leadership, File(a => a.PartnerAgency = PartnerAgency.LSPD)).EndPartner);
        Assert.False(StaffRights.Of(Leadership, File()).EndPartner);
    }
}
