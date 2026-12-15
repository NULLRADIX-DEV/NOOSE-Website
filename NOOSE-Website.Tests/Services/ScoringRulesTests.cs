using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Unit tests for <see cref="ScoringRules"/>.</summary>
public sealed class ScoringRulesTests
{
    [Fact]
    public void Every_kind_has_a_weight()
    {
        foreach (var kind in Enum.GetValues<ScoreKind>())
        {
            Assert.True(ScoringRules.Weights.ContainsKey(kind), $"{kind} has no weight");
            Assert.True(ScoringRules.Weights[kind].Base > 0, $"{kind} earns nothing");
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(24, 0)]
    [InlineData(25, 1)]
    [InlineData(100, 2)]
    [InlineData(400, 4)]
    [InlineData(2500, 10)]
    [InlineData(1_000_000, 20)]
    public void Text_bonus_grows_with_the_square_root_and_stops_at_the_cap(int chars, int bonus)
        => Assert.Equal(bonus, ScoringRules.TextBonus(chars, 20));

    [Fact]
    public void A_written_operation_outweighs_a_bare_membership()
    {
        var (opBase, opText) = ScoringRules.Score(ScoreKind.Operation, 3000);
        var (memberBase, memberText) = ScoringRules.Score(ScoreKind.Membership, 0);

        Assert.True(opBase + opText >= 10 * (memberBase + memberText));
    }

    [Fact]
    public void Markup_counts_half_of_plain_text()
    {
        Assert.Equal(ScoringRules.TextBonus(1250, 15), ScoringRules.Score(ScoreKind.Activity, 2500).Text);
        Assert.True(ScoringRules.Score(ScoreKind.Activity, 2500).Text < ScoringRules.TextBonus(2500, 15));
    }

    [Fact]
    public void Too_short_log_entries_earn_nothing()
    {
        Assert.Equal((0, 0), ScoringRules.Score(ScoreKind.LogEntry, 5));
        Assert.Equal((2, 0), ScoringRules.Score(ScoreKind.LogEntry, 20));
    }
}
