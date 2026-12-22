using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class BadgeNumbersTests
{
    [Fact]
    public void All_ContainsTheNumbersFromOneToForty()
    {
        Assert.Equal(40, BadgeNumbers.All.Count);
        Assert.Equal("1", BadgeNumbers.All[0]);
        Assert.Equal("40", BadgeNumbers.All[39]);
        Assert.Equal(Enumerable.Range(1, 40), BadgeNumbers.All.Select(int.Parse));
    }

    [Theory]
    [InlineData("1")]
    [InlineData(" 14 ")]
    [InlineData("40")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowed_AcceptsNumbersAndEmpty(string? value)
        => Assert.True(BadgeNumbers.IsAllowed(value));

    [Theory]
    [InlineData("0")]
    [InlineData("41")]
    [InlineData("07")]
    [InlineData("XIV")]
    [InlineData("NOOSE-1")]
    public void IsAllowed_RejectsOtherValues(string value)
        => Assert.False(BadgeNumbers.IsAllowed(value));

    [Theory]
    [InlineData(" 14 ", "14")]
    [InlineData(" legacy ", "legacy")]
    [InlineData(" ", null)]
    public void Normalize_Trims(string value, string? expected)
        => Assert.Equal(expected, BadgeNumbers.Normalize(value));

    [Fact]
    public void SortKey_OrdersByNumberAndPutsOtherValuesLast()
        => Assert.Equal(["2", "10", "legacy"],
            new[] { "10", "legacy", "2" }.OrderBy(BadgeNumbers.SortKey));
}
