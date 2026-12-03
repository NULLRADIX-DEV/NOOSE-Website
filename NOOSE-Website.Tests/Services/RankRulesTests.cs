using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Unit tests for the rank thresholds and role predicates.</summary>
public class RankRulesTests
{
    public static TheoryData<Rank> AllRanks()
    {
        var data = new TheoryData<Rank>();
        foreach (var rank in Enum.GetValues<Rank>())
        {
            data.Add(rank);
        }
        return data;
    }

    [Fact]
    public void The_floors_sit_on_the_deputy_and_assistant_ranks()
    {
        Assert.Equal(Rank.DeputySectionChief, RankRules.LeadershipFloor);
        Assert.Equal(Rank.AssistantSpecialAgentInCharge, RankRules.DepartmentLeadFloor);
        Assert.True(RankRules.DepartmentLeadFloor < RankRules.LeadershipFloor);
        Assert.True(RankRules.LeadershipFloor < DivisionRules.BoardFloor);
    }

    [Theory]
    [InlineData(Rank.SpecialAgentInCharge, false)]
    [InlineData(Rank.DeputySectionChief, true)]
    [InlineData(Rank.SectionChief, true)]
    [InlineData(Rank.AssistantDirector, false)]
    [InlineData(Rank.Director, false)]
    [InlineData(null, false)]
    public void IsDivisionLead_IsExactlyTheDeputyAndTheSectionChief(Rank? rank, bool expected)
        => Assert.Equal(expected, RankRules.IsDivisionLead(rank));

    [Theory]
    [InlineData(Rank.SeniorSpecialAgent, false)]
    [InlineData(Rank.AssistantSpecialAgentInCharge, true)]
    [InlineData(Rank.SpecialAgentInCharge, true)]
    [InlineData(Rank.DeputySectionChief, false)]
    [InlineData(Rank.SectionChief, false)]
    [InlineData(null, false)]
    public void IsDepartmentLead_IsExactlyTheAssistantAndTheSpecialAgentInCharge(Rank? rank, bool expected)
        => Assert.Equal(expected, RankRules.IsDepartmentLead(rank));

    [Theory]
    [MemberData(nameof(AllRanks))]
    public void A_rank_is_never_a_division_and_a_department_lead_at_once(Rank rank)
        => Assert.False(RankRules.IsDivisionLead(rank) && RankRules.IsDepartmentLead(rank));

    [Theory]
    [MemberData(nameof(AllRanks))]
    public void Leadership_on_the_principal_follows_the_floor(Rank rank)
    {
        var actor = ClaimsPrincipalBuilder.Agent("a").WithRank(rank).Build();

        Assert.Equal(rank >= RankRules.LeadershipFloor, actor.IsLeadership());
    }

    [Fact]
    public void The_deputy_has_the_leadership_of_the_section_chief_and_the_assistant_has_none()
    {
        var deputy = ClaimsPrincipalBuilder.Agent("d").WithRank(Rank.DeputySectionChief).Build();
        var chief = ClaimsPrincipalBuilder.Agent("c").WithRank(Rank.SectionChief).Build();
        var assistant = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.AssistantSpecialAgentInCharge).Build();
        var charge = ClaimsPrincipalBuilder.Agent("s").WithRank(Rank.SpecialAgentInCharge).Build();

        Assert.Equal(chief.IsLeadership(), deputy.IsLeadership());
        Assert.Equal(chief.MayClassifiedRead(), deputy.MayClassifiedRead());
        Assert.Equal(chief.MayAllTaskforcesSee(), deputy.MayAllTaskforcesSee());
        Assert.Equal(charge.IsLeadership(), assistant.IsLeadership());
        Assert.False(assistant.IsLeadership());
        Assert.False(assistant.IsBoard());
        Assert.False(deputy.IsBoard());
    }
}
