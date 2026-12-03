using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Unit tests for the Administration Division flag rules.</summary>
public class AdministrationMembershipRulesTests
{
    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void MayHold_EveryRank(Rank rank)
        => Assert.True(AdministrationMembershipRules.MayHold(rank));

    /// <summary>A rankless account never belongs to the Administration Division.</summary>
    [Fact]
    public void MayHold_WithoutRankMayNot()
        => Assert.False(AdministrationMembershipRules.MayHold(null));

    [Fact]
    public void MinimumRank_IsTrainee()
        => Assert.Equal(Rank.Trainee, AdministrationMembershipRules.MinimumRank);

    [Fact]
    public void RequireMayHold_PassesForATrainee()
        => AdministrationMembershipRules.RequireMayHold(Rank.Trainee, "Die Administration Division");

    [Fact]
    public void RequireMayHold_NamesTheDivision()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => AdministrationMembershipRules.RequireMayHold(null, "Die Administration Division"));

        Assert.Contains("Administration Division", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>Switches and guard share one sentence.</summary>
    [Fact]
    public void Hint_IsTheSentenceTheGuardThrows()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => AdministrationMembershipRules.RequireMayHold(null, AdministrationMembershipRules.Name));

        Assert.Equal(ex.Message, AdministrationMembershipRules.Hint);
        Assert.Equal("Die Administration Division gibt es nur für freigegebene Agenten mit Dienstgrad.", AdministrationMembershipRules.Hint);
    }

    [Fact]
    public void ColumnLabel_NamesTheDivisionNotTheOldBranch()
    {
        Assert.Equal("Administration", AdministrationMembershipRules.ColumnLabel);
        Assert.DoesNotContain("HRB", AdministrationMembershipRules.Hint, StringComparison.Ordinal);
    }
}
