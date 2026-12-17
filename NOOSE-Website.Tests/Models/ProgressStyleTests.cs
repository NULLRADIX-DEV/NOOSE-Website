using System.Globalization;
using NOOSE_Website.Models;

namespace NOOSE_Website.Tests.Models;

/// <summary>Progress bars scale instead of resizing, with a culture-proof number.</summary>
public sealed class ProgressStyleTests
{
    [Fact]
    public void ScaleX_uses_invariant_culture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal("transform:scaleX(0.4);transform-origin:left", ProgressStyle.ScaleX(40));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(-5, "transform:scaleX(0);transform-origin:left")]
    [InlineData(130, "transform:scaleX(1);transform-origin:left")]
    [InlineData(double.NaN, "transform:scaleX(0);transform-origin:left")]
    public void ScaleX_clamps(double percent, string expected) => Assert.Equal(expected, ProgressStyle.ScaleX(percent));
}
