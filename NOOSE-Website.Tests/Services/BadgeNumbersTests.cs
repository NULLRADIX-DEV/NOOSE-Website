using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class BadgeNumbersTests
{
    [Fact]
    public void All_ContainsTheNumbersFromOneToNinetyNine()
    {
        Assert.Equal(99, BadgeNumbers.All.Count);
        Assert.Equal("01", BadgeNumbers.All[0]);
        Assert.Equal("99", BadgeNumbers.All[98]);
        Assert.Equal(Enumerable.Range(1, 99), BadgeNumbers.All.Select(int.Parse));
    }

    [Theory]
    [InlineData("1")]
    [InlineData(" 14 ")]
    [InlineData("07")]
    [InlineData("99")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowed_AcceptsNumbersAndEmpty(string? value)
        => Assert.True(BadgeNumbers.IsAllowed(value));

    [Theory]
    [InlineData("0")]
    [InlineData("00")]
    [InlineData("100")]
    [InlineData("007")]
    [InlineData("XIV")]
    [InlineData("NOOSE-1")]
    public void IsAllowed_RejectsOtherValues(string value)
        => Assert.False(BadgeNumbers.IsAllowed(value));

    [Theory]
    [InlineData(" 14 ", "14")]
    [InlineData(" 4 ", "04")]
    [InlineData("04", "04")]
    [InlineData("0", "0")]
    [InlineData(" legacy ", "legacy")]
    [InlineData(" ", null)]
    public void Normalize_TrimsAndPads(string value, string? expected)
        => Assert.Equal(expected, BadgeNumbers.Normalize(value));

    [Fact]
    public void SortKey_OrdersByNumberAndPutsOtherValuesLast()
        => Assert.Equal(["2", "10", "legacy"],
            new[] { "10", "legacy", "2" }.OrderBy(BadgeNumbers.SortKey));
}
