using System.Globalization;
using System.Runtime.CompilerServices;

using NOOSE_Website.Models;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Pins that the meter fill is driven by the rounded percentage.</summary>
public sealed class RatioMeterRoundingTests
{
    private static string SourceFile([CallerFilePath] string path = "") => path;

    private static string Fill(double share) => ProgressStyle.ScaleX(Math.Round(share * 100, MidpointRounding.AwayFromZero));

    [Fact]
    public void Component_scales_the_fill_by_the_rounded_percentage()
    {
        var source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..",
            "NOOSE-Website", "Components", "Common", "Shared", "Charts", "RatioMeter.razor"));
        Assert.Contains("ProgressStyle.ScaleX(Math.Round(share * 100, MidpointRounding.AwayFromZero))", source);
        Assert.Contains("(share * 100).ToString(\"0\", CultureInfo.InvariantCulture)", source);
    }

    [Theory]
    [InlineData(0.0, "0")]
    [InlineData(1.0, "1")]
    [InlineData(0.125, "0.13")]
    [InlineData(0.005, "0.01")]
    [InlineData(0.333, "0.33")]
    [InlineData(0.995, "1")]
    public void Fill_uses_the_rounded_percentage_in_de_DE(double share, string scale)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal($"transform:scaleX({scale});transform-origin:left", Fill(share));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
