using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Decorations;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who may hand out which rank to whom: the fine gate behind every rank write, and the predicate the buttons mirror.</summary>
public class PromotionRulesTests
{
    private static PromotionStanding Standing(Rank? rank, Division? home = null, bool admin = false)
        => new(admin, rank, home);

    private static readonly Division?[] AllHomes = [Division.Id, Division.Hrt, null];

    private static readonly Rank?[] AllFrom = [null, .. RankDisplay.All.Select(r => (Rank?)r)];

    // ---- the thresholds ----

    [Fact]
    public void The_coarse_gate_opens_at_deputy_section_chief_and_the_board_starts_two_levels_up()
    {
        Assert.Equal(Rank.DeputySectionChief, PromotionRules.DeciderFloor);
        Assert.Equal(RankRules.LeadershipFloor, PromotionRules.DeciderFloor);
        Assert.Equal(Rank.DeputySectionChief, PromotionRules.SectionChiefCeiling);
        Assert.Equal(Rank.AssistantDirector, DivisionRules.BoardFloor);
        Assert.Equal(DivisionRules.BoardFloor, DecorationRules.SignatoryFloor);
        // shared floor
        Assert.Equal(RankRules.LeadershipFloor, LeadershipChart.RankFloor);
    }

    [Theory]
    [InlineData(Rank.Trainee, false)]
    [InlineData(Rank.SpecialAgent, false)]
    [InlineData(Rank.SeniorSpecialAgent, false)]
    [InlineData(Rank.AssistantSpecialAgentInCharge, false)]
    [InlineData(Rank.SpecialAgentInCharge, false)]
    [InlineData(Rank.DeputySectionChief, true)]
    [InlineData(Rank.SectionChief, true)]
    [InlineData(Rank.AssistantDirector, true)]
    [InlineData(Rank.DeputyDirector, true)]
    [InlineData(Rank.Director, true)]
    public void The_standing_passes_the_coarse_gate_like_the_claims_do(Rank rank, bool expected)
    {
        Assert.Equal(expected, Standing(rank).MayDecideAny);
        Assert.Equal(expected, ClaimsPrincipalBuilder.Agent().WithRank(rank).Build().MayPromotionDecide());
    }

    [Fact]
    public void An_admin_and_nobody_else_without_a_rank_passes_the_coarse_gate()
    {
        Assert.True(Standing(null, admin: true).MayDecideAny);
        Assert.False(Standing(null).MayDecideAny);
    }

    // ---- Board and admin: everything ----

    [Theory]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void The_board_assigns_every_rank_in_every_division(Rank actorRank)
    {
        var actor = Standing(actorRank, Division.Id);

        foreach (var home in AllHomes)
        {
            foreach (var from in AllFrom)
            {
                foreach (var to in RankDisplay.All)
                {
                    Assert.True(PromotionRules.MayAssign(actor, home, from, to), $"{home} {from} -> {to}");
                    Assert.Null(PromotionRules.Refusal(actor, home, from, to));
                }
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SectionChief)]
    public void An_admin_assigns_every_rank_whatever_their_own_rank(Rank? actorRank)
    {
        var actor = Standing(actorRank, null, admin: true);

        Assert.True(PromotionRules.MayAssign(actor, Division.Hrt, null, Rank.Director));
        Assert.True(PromotionRules.MayAssign(actor, Division.Id, Rank.Director, Rank.Trainee));
        Assert.True(actor.SeesAll);
    }

    // ---- leads ----

    [Theory]
    // own division
    [InlineData(Division.Id, Rank.SpecialAgent, Rank.SeniorSpecialAgent, true)]
    [InlineData(Division.Id, Rank.Trainee, Rank.SpecialAgent, true)]
    [InlineData(Division.Id, Rank.SeniorSpecialAgent, Rank.AssistantSpecialAgentInCharge, true)]
    [InlineData(Division.Id, Rank.SeniorSpecialAgent, Rank.SpecialAgentInCharge, true)]
    [InlineData(Division.Id, Rank.SpecialAgentInCharge, Rank.SeniorSpecialAgent, true)]
    [InlineData(Division.Id, Rank.SpecialAgent, Rank.Trainee, true)]
    // too high
    [InlineData(Division.Id, Rank.SpecialAgentInCharge, Rank.DeputySectionChief, false)]
    [InlineData(Division.Id, Rank.SpecialAgentInCharge, Rank.SectionChief, false)]
    [InlineData(Division.Id, Rank.SpecialAgent, Rank.AssistantDirector, false)]
    [InlineData(Division.Id, Rank.SpecialAgent, Rank.Director, false)]
    // never a peer or a Board member, even down
    [InlineData(Division.Id, Rank.DeputySectionChief, Rank.SpecialAgentInCharge, false)]
    [InlineData(Division.Id, Rank.SectionChief, Rank.SpecialAgentInCharge, false)]
    [InlineData(Division.Id, Rank.AssistantDirector, Rank.SpecialAgent, false)]
    [InlineData(Division.Id, Rank.Director, Rank.Trainee, false)]
    // a foreign or unknown division
    [InlineData(Division.Hrt, Rank.SpecialAgent, Rank.SeniorSpecialAgent, false)]
    [InlineData(null, Rank.SpecialAgent, Rank.SeniorSpecialAgent, false)]
    // first release
    [InlineData(Division.Id, null, Rank.Trainee, true)]
    [InlineData(Division.Id, null, Rank.SpecialAgentInCharge, true)]
    [InlineData(Division.Id, null, Rank.DeputySectionChief, false)]
    [InlineData(Division.Id, null, Rank.SectionChief, false)]
    [InlineData(Division.Hrt, null, Rank.SpecialAgent, false)]
    public void A_section_chief_of_the_id_assigns_only_inside_the_id_and_below_deputy_section_chief(
        Division? target, Rank? from, Rank to, bool expected)
    {
        var actor = Standing(Rank.SectionChief, Division.Id);

        Assert.Equal(expected, PromotionRules.MayAssign(actor, target, from, to));
        Assert.Equal(expected, PromotionRules.Refusal(actor, target, from, to) is null);
    }

    [Fact]
    public void A_deputy_section_chief_assigns_exactly_like_a_section_chief()
    {
        foreach (var home in AllHomes)
        {
            var chief = Standing(Rank.SectionChief, home);
            var deputy = Standing(Rank.DeputySectionChief, home);
            foreach (var target in AllHomes)
            {
                foreach (var from in AllFrom)
                {
                    foreach (var to in RankDisplay.All)
                    {
                        Assert.Equal(PromotionRules.MayAssign(chief, target, from, to), PromotionRules.MayAssign(deputy, target, from, to));
                        Assert.Equal(PromotionRules.Refusal(chief, target, from, to), PromotionRules.Refusal(deputy, target, from, to));
                    }
                }
            }
            Assert.Equal(PromotionRules.ReleaseDivision(chief), PromotionRules.ReleaseDivision(deputy));
        }
    }

    [Theory]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.DeputySectionChief)]
    public void The_ceiling_for_a_division_lead_is_the_deputy_section_chief(Rank actorRank)
    {
        var actor = Standing(actorRank, Division.Id);

        Assert.True(PromotionRules.MayAssign(actor, Division.Id, Rank.SpecialAgent, Rank.SpecialAgentInCharge));
        Assert.False(PromotionRules.MayAssign(actor, Division.Id, Rank.SpecialAgent, Rank.DeputySectionChief));
        Assert.False(PromotionRules.MayAssign(actor, Division.Id, Rank.DeputySectionChief, Rank.SpecialAgent));
        Assert.False(PromotionRules.MayAssign(actor, Division.Id, null, Rank.SectionChief));
    }

    [Theory]
    [InlineData(Division.Hrt, true)]
    [InlineData(Division.Id, false)]
    public void A_section_chief_of_the_hrt_assigns_only_inside_the_hrt(Division target, bool expected)
    {
        var actor = Standing(Rank.SectionChief, Division.Hrt);

        Assert.Equal(expected, PromotionRules.MayAssign(actor, target, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
        Assert.Equal(expected, PromotionRules.MayAssign(actor, target, null, Rank.SpecialAgent));
    }

    [Fact]
    public void A_section_chief_without_a_known_home_assigns_nothing()
    {
        var actor = Standing(Rank.SectionChief, null);

        foreach (var home in AllHomes)
        {
            Assert.False(PromotionRules.MayAssign(actor, home, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
            Assert.False(PromotionRules.MayAssign(actor, home, null, Rank.Trainee));
        }
    }

    // ---- others ----

    [Theory]
    [InlineData(null)]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void Below_deputy_section_chief_nothing_is_assigned(Rank? actorRank)
    {
        var actor = Standing(actorRank, Division.Id);

        foreach (var home in AllHomes)
        {
            foreach (var from in AllFrom)
            {
                foreach (var to in RankDisplay.All)
                {
                    Assert.False(PromotionRules.MayAssign(actor, home, from, to), $"{home} {from} -> {to}");
                }
            }
        }
    }

    [Fact]
    public void The_refusal_says_what_the_actor_may_do_instead()
    {
        var sectionChief = Standing(Rank.SectionChief, Division.Id);

        Assert.Contains("eigenen Abteilung",
            PromotionRules.Refusal(sectionChief, Division.Hrt, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
        Assert.Contains("ab Deputy Section Chief",
            PromotionRules.Refusal(sectionChief, Division.Id, Rank.SpecialAgent, Rank.SectionChief));
        Assert.Contains("ab Deputy Section Chief",
            PromotionRules.Refusal(Standing(Rank.DeputySectionChief, Division.Id), Division.Id, Rank.SpecialAgent, Rank.DeputySectionChief));
        Assert.Contains("eigenen Abteilung",
            PromotionRules.Refusal(Standing(Rank.DeputySectionChief, Division.Id), Division.Hrt, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
        Assert.Contains("Board", PromotionRules.Refusal(Standing(Rank.AssistantSpecialAgentInCharge, Division.Id), Division.Id, null, Rank.Trainee));
        Assert.Contains("Board", PromotionRules.Refusal(Standing(Rank.SpecialAgentInCharge, Division.Id), Division.Id, null, Rank.Trainee));
        Assert.Contains("Board", PromotionRules.Refusal(Standing(Rank.SeniorSpecialAgent), Division.Id, null, Rank.Trainee));
    }

    [Fact]
    public void RequireMayAssign_throws_unauthorized_with_that_message_and_otherwise_stays_silent()
    {
        var sectionChief = Standing(Rank.SectionChief, Division.Id);

        var ex = Assert.Throws<UnauthorizedAccessException>(() =>
            PromotionRules.RequireMayAssign(sectionChief, Division.Hrt, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
        Assert.Equal(PromotionRules.Refusal(sectionChief, Division.Hrt, Rank.SpecialAgent, Rank.SeniorSpecialAgent), ex.Message);
        Assert.Null(Record.Exception(() =>
            PromotionRules.RequireMayAssign(sectionChief, Division.Id, Rank.SpecialAgent, Rank.SeniorSpecialAgent)));
    }

    // ---- what a picker offers ----

    [Theory]
    [InlineData(Rank.SectionChief, Division.Hrt, Division.Hrt)]
    [InlineData(Rank.DeputySectionChief, Division.Id, Division.Id)]
    [InlineData(Rank.SectionChief, Division.Id, Division.Id)]
    [InlineData(Rank.DeputySectionChief, Division.Hrt, Division.Hrt)]
    public void Without_a_division_picker_the_release_goes_into_the_division_the_actor_may_assign(
        Rank rank, Division home, Division expected)
    {
        var actor = Standing(rank, home);

        var division = PromotionRules.ReleaseDivision(actor);

        Assert.Equal(expected, division);
        Assert.NotEmpty(PromotionRules.AssignableRanks(actor, division, null));
    }

    [Fact]
    public void The_picker_offers_the_board_every_rank_and_a_section_chief_the_five_below_the_deputy()
    {
        Assert.Equal(RankDisplay.All,
            PromotionRules.AssignableRanks(Standing(Rank.AssistantDirector), Division.Id, Rank.SpecialAgent));
        Assert.Equal(RankDisplay.All,
            PromotionRules.AssignableRanks(Standing(null, admin: true), Division.Hrt, null));

        var sectionChief = Standing(Rank.SectionChief, Division.Id);
        Assert.Equal(
            [Rank.Trainee, Rank.SpecialAgent, Rank.SeniorSpecialAgent, Rank.AssistantSpecialAgentInCharge, Rank.SpecialAgentInCharge],
            PromotionRules.AssignableRanks(sectionChief, Division.Id, Rank.SpecialAgent));
        Assert.Equal(
            PromotionRules.AssignableRanks(sectionChief, Division.Id, Rank.SpecialAgent),
            PromotionRules.AssignableRanks(Standing(Rank.DeputySectionChief, Division.Id), Division.Id, Rank.SpecialAgent));
        Assert.Empty(PromotionRules.AssignableRanks(sectionChief, Division.Hrt, Rank.SpecialAgent));
        Assert.Empty(PromotionRules.AssignableRanks(sectionChief, Division.Id, Rank.SectionChief));
    }

    [Theory]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void The_picker_offers_a_department_lead_nothing(Rank rank)
    {
        var lead = Standing(rank, Division.Id);

        Assert.Empty(PromotionRules.AssignableRanks(lead, Division.Id, null));
        Assert.Empty(PromotionRules.AssignableRanks(lead, Division.Hrt, null));
        Assert.Empty(PromotionRules.AssignableRanks(lead, Division.Id, Rank.Trainee));
        Assert.Empty(PromotionRules.AssignableRanks(Standing(Rank.SeniorSpecialAgent), Division.Id, null));
    }

    // ---- one request, one row: buttons and the list ----

    private static Agent Target(string id, Rank? rank, Division? home, bool isTru = false)
        => Seed.Agent(id, rank ?? Rank.Trainee, configure: a =>
        {
            a.Rank = rank;
            a.Division = home;
            a.IsTRU = isTru;
        });

    [Fact]
    public void A_section_chief_decides_a_request_of_their_own_division_up_to_special_agent_in_charge()
    {
        var actor = Standing(Rank.SectionChief, Division.Id);

        Assert.True(PromotionRules.MayDecide(actor, Target("own", Rank.SpecialAgent, Division.Id), Rank.SeniorSpecialAgent));
        Assert.True(PromotionRules.MayDecide(actor, Target("derived", Rank.Trainee, null), Rank.SpecialAgent));
        Assert.False(PromotionRules.MayDecide(actor, Target("own", Rank.SpecialAgent, Division.Id), Rank.SectionChief));
        Assert.False(PromotionRules.MayDecide(actor, Target("foreign", Rank.SpecialAgent, Division.Hrt), Rank.SeniorSpecialAgent));
        Assert.False(PromotionRules.MayDecide(actor, Target("hrt", Rank.SpecialAgent, null, isTru: true), Rank.SeniorSpecialAgent));
        Assert.False(PromotionRules.MayDecide(actor, Target("peer", Rank.SectionChief, Division.Id), Rank.SpecialAgentInCharge));
        Assert.False(PromotionRules.MayDecide(actor, null, Rank.SpecialAgent));
    }

    [Fact]
    public void The_board_and_admins_decide_every_request_and_nobody_below_deputy_section_chief_any()
    {
        var target = Target("t", Rank.SpecialAgent, Division.Hrt, isTru: true);

        Assert.True(PromotionRules.MayDecide(Standing(Rank.AssistantDirector), target, Rank.Director));
        Assert.True(PromotionRules.MayDecide(Standing(null, admin: true), target, Rank.SectionChief));
        Assert.False(PromotionRules.MayDecide(Standing(Rank.AssistantSpecialAgentInCharge, Division.Hrt), target, Rank.SeniorSpecialAgent));
        Assert.False(PromotionRules.MayDecide(Standing(Rank.SpecialAgentInCharge, Division.Hrt), target, Rank.SeniorSpecialAgent));
        Assert.False(PromotionRules.MayDecide(Standing(Rank.SpecialAgentInCharge, Division.Id), Target("new", null, null), Rank.Trainee));
    }

    [Fact]
    public void The_list_shows_the_board_and_admins_everything_a_section_chief_only_what_they_may_decide()
    {
        var own = Target("own", Rank.SpecialAgent, Division.Id);
        var hrt = Target("hrt", Rank.SpecialAgent, Division.Hrt, isTru: true);
        var peer = Target("peer", Rank.SectionChief, Division.Id);
        var all = new[] { own, hrt, peer };

        Assert.All(all, t => Assert.True(PromotionRules.MayDecide(Standing(Rank.Director), t, Rank.Director)));
        Assert.All(all, t => Assert.True(PromotionRules.MayDecide(Standing(null, admin: true), t, Rank.SectionChief)));
        var sectionChief = Standing(Rank.SectionChief, Division.Id);
        Assert.Equal([own], all.Where(t => PromotionRules.MayDecide(sectionChief, t, Rank.SeniorSpecialAgent)).ToList());
        Assert.Empty(all.Where(t => PromotionRules.MayDecide(sectionChief, t, Rank.SectionChief)));
        Assert.All(all, t => Assert.False(PromotionRules.MayDecide(Standing(Rank.SpecialAgentInCharge, Division.Id), t, Rank.SeniorSpecialAgent)));
    }

    [Theory]
    [InlineData(Rank.Director, Division.Hrt, Rank.Trainee, true)]
    [InlineData(Rank.AssistantDirector, Division.Id, Rank.Director, true)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.SpecialAgent, true)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.SpecialAgentInCharge, true)]
    [InlineData(Rank.SectionChief, Division.Hrt, Rank.SpecialAgent, false)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.DeputySectionChief, false)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.SectionChief, false)]
    [InlineData(Rank.SectionChief, Division.Id, Rank.Director, false)]
    [InlineData(Rank.DeputySectionChief, Division.Id, Rank.SpecialAgentInCharge, true)]
    [InlineData(Rank.DeputySectionChief, Division.Hrt, Rank.SpecialAgent, false)]
    [InlineData(Rank.DeputySectionChief, Division.Id, Rank.DeputySectionChief, false)]
    [InlineData(Rank.AssistantSpecialAgentInCharge, Division.Id, Rank.Trainee, false)]
    [InlineData(Rank.SpecialAgentInCharge, Division.Id, Rank.Trainee, false)]
    [InlineData(Rank.SeniorSpecialAgent, Division.Id, Rank.Trainee, false)]
    public void Turning_an_agent_into_a_partner_is_a_rank_write(Rank actorRank, Division target, Rank from, bool expected)
    {
        var actor = Standing(actorRank, Division.Id);

        Assert.Equal(expected, PromotionRules.MayConvertToPartner(actor, target, from));
        if (expected)
        {
            PromotionRules.RequireMayConvertToPartner(actor, target, from);
        }
        else
        {
            Assert.Throws<UnauthorizedAccessException>(() => PromotionRules.RequireMayConvertToPartner(actor, target, from));
        }
    }

    [Fact]
    public void An_admin_may_turn_anybody_into_a_partner()
        => Assert.True(PromotionRules.MayConvertToPartner(Standing(null, admin: true), Division.Hrt, Rank.Director));

    // ---- the standing itself ----

    [Fact]
    public void The_claims_standing_carries_rank_admin_flag_and_home()
    {
        var hrtChief = ClaimsPrincipalBuilder.Agent().WithRank(Rank.SectionChief).AsDivision(Division.Hrt).AsTru().Build();
        var derived = ClaimsPrincipalBuilder.Agent().WithRank(Rank.SectionChief).AsTru().Build();
        var board = ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).AsDivision(Division.Hrt).Build();
        var admin = ClaimsPrincipalBuilder.Agent().AsAdmin().Build();

        Assert.Equal(new PromotionStanding(false, Rank.SectionChief, Division.Hrt), PromotionStanding.Of(hrtChief));
        // an older cookie without the division claim derives the home from the TRU claim
        Assert.Equal(Division.Hrt, PromotionStanding.Of(derived).Home);
        Assert.True(PromotionStanding.Of(board).IsBoard);
        Assert.Equal(Division.Hrt, PromotionStanding.Of(board).Home);
        Assert.Equal(new PromotionStanding(true, null, null), PromotionStanding.Of(admin));
    }

    [Fact]
    public void The_row_standing_is_the_row_not_the_claims()
    {
        var claims = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.Director).AsDivision(Division.Hrt).Build();
        var row = Seed.Agent("a", Rank.SectionChief, configure: a => a.Division = Division.Id);

        var standing = PromotionStanding.Of(claims, row);

        Assert.Equal(Rank.SectionChief, standing.ActorRank);
        Assert.Equal(Division.Id, standing.Home);
        Assert.False(standing.IsAdmin);
        // the admin flag is still the one of the session
        Assert.True(PromotionStanding.Of(ClaimsPrincipalBuilder.Agent("a").AsAdmin().Build(), row).IsAdmin);
    }

    [Fact]
    public void A_row_of_the_dissolved_ctd_stands_in_the_id()
    {
        var row = Seed.Agent("a", Rank.SectionChief, configure: a => a.Division = Division.Ctd);

        Assert.Equal(Division.Id, PromotionStanding.Of(row).Home);
        Assert.True(PromotionRules.MayAssign(PromotionStanding.Of(row), Division.Id, Rank.SpecialAgent, Rank.SeniorSpecialAgent));
    }

    [Fact]
    public void A_row_that_is_gone_inactive_external_or_without_rank_stands_for_no_rank()
    {
        var claims = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.Director).Build();
        var nobody = new PromotionStanding(false, null, null);

        Assert.Equal(nobody, PromotionStanding.Of(claims, null));
        Assert.Equal(nobody, PromotionStanding.Of(claims, Seed.Agent("a", Rank.Director, AgentStatus.Terminated)));
        Assert.Equal(nobody, PromotionStanding.Of(claims, Seed.Agent("a", Rank.Director, AgentStatus.Blocked)));
        Assert.Equal(nobody, PromotionStanding.Of(claims, Seed.Agent("a", Rank.Director,
            configure: a => a.PartnerAgency = PartnerAgency.LSPD)));
        Assert.Equal(nobody, PromotionStanding.Of(claims, Seed.Agent("a", Rank.Director, configure: a => a.Rank = null)));
    }

    [Fact]
    public void The_standing_of_a_bare_row_takes_the_admin_flag_from_an_active_row_only()
    {
        Assert.True(PromotionStanding.Of(Seed.Agent("a", Rank.Trainee, configure: a => a.IsAdmin = true)).IsAdmin);
        Assert.False(PromotionStanding.Of(Seed.Agent("a", Rank.Director, AgentStatus.Terminated, a => a.IsAdmin = true)).IsAdmin);
        Assert.Equal(new PromotionStanding(false, null, null), PromotionStanding.Of((Agent?)null));
    }

    // ---- direction ----

    [Theory]
    [InlineData(Rank.DeputyDirector, Rank.DeputySectionChief, true)]
    [InlineData(Rank.SpecialAgent, Rank.SeniorSpecialAgent, false)]
    [InlineData(Rank.SpecialAgent, Rank.SpecialAgent, false)]
    [InlineData(null, Rank.Trainee, false)]
    public void A_lower_target_is_a_demotion(Rank? from, Rank to, bool demotion)
    {
        Assert.Equal(demotion, PromotionRules.IsDemotion(from, to));
        Assert.Equal(demotion ? "Degradierung" : "Beförderung", PromotionRules.HistoryLabel(from, to));
    }

    private static AgentRankHistory Row(Rank? alt, Rank neu, DateTime at) => new() { AgentId = "a", Alt = alt, New = neu, Timestamp = at };

    [Fact]
    public void The_rank_before_a_moment_comes_from_the_history()
    {
        var t0 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var history = new[] { Row(null, Rank.Trainee, t0), Row(Rank.Trainee, Rank.SpecialAgent, t0.AddDays(1)) };

        Assert.Equal(Rank.Trainee, PromotionRules.RankBefore(history, t0.AddHours(1), Rank.SpecialAgent));
        // decision row excluded
        Assert.Equal(Rank.Trainee, PromotionRules.RankBefore(history, t0.AddDays(1), Rank.SpecialAgent));
        Assert.Equal(Rank.SpecialAgent, PromotionRules.RankBefore(history, t0.AddDays(2), Rank.SpecialAgent));
        Assert.Null(PromotionRules.RankBefore(history, t0.AddDays(-1), Rank.SpecialAgent));
        Assert.Equal(Rank.SpecialAgent, PromotionRules.RankBefore(history, null, Rank.SpecialAgent));
        Assert.Equal(Rank.Director, PromotionRules.RankBefore([], t0, Rank.Director));
    }
}
