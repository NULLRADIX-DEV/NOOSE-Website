using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>People are found by any word the caller hands over, and by no other.</summary>
public sealed class NameChoiceTests
{
    private static readonly NameChoice Agent = new("a1", "Kestrel", "Milo Varga, 044");

    [Theory]
    [InlineData("kest")]
    [InlineData("044")]
    [InlineData(" varga ")]
    [InlineData("")]
    [InlineData(null)]
    public void A_part_of_it_is_enough(string? text) => Assert.True(Agent.Fits(text));

    [Fact]
    public void Someone_else_stays_out() => Assert.False(Agent.Fits("Bandit"));

    [Fact]
    public void A_name_that_was_not_handed_over_finds_nobody() => Assert.False(new NameChoice("a1", "Kestrel", "044").Fits("Varga"));
}
