using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>Numbers read the way agents type them.</summary>
public sealed class NumberTextTests
{
    [Theory]
    [InlineData("5", "5")]
    [InlineData(" 1 250 ", "1250")]
    [InlineData("1250,5", "1250.5")]
    [InlineData("1.250,75", "1250.75")]
    [InlineData("1.500", "1500")]
    [InlineData("12.345.678", "12345678")]
    [InlineData("1.5", "1.5")]
    [InlineData("-3", "-3")]
    [InlineData(",5", "0.5")]
    public void A_typed_number_is_read(string text, string expected)
    {
        Assert.True(NumberText.TryRead(text, out var value), text);
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("viel")]
    [InlineData("1,2,3")]
    [InlineData("5 $")]
    public void Anything_else_is_no_number(string? text) => Assert.False(NumberText.TryRead(text, out _));

    [Fact]
    public void A_field_shows_a_comma_and_no_thousands()
    {
        Assert.Equal("1250,5", NumberText.Write(1250.50m));
        Assert.Equal("1000000", NumberText.Write(1_000_000m));
        Assert.Equal(string.Empty, NumberText.Write(null));
    }
}
