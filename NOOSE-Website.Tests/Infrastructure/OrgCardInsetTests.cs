using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Pins the hover ring of the org card to its border box.</summary>
public sealed partial class OrgCardInsetTests
{
    private static string SourceFile([CallerFilePath] string path = "") => path;

    [GeneratedRegex(@"\.org-card::after\s*\{(?<body>[^}]*)\}")]
    private static partial Regex RingRegex();

    [Fact]
    public void Hover_ring_sits_one_pixel_outside_the_border()
    {
        var css = File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..",
            "NOOSE-Website", "Components", "Pages", "OrgChart", "OrgChartPanel.razor.css"));
        var ring = RingRegex().Match(css);
        Assert.True(ring.Success, "No .org-card::after rule");
        Assert.Contains("position: absolute;", ring.Groups["body"].Value);
        Assert.Contains("inset: -1px;", ring.Groups["body"].Value);
        Assert.Contains("box-shadow: 0 0 0 1px var(--mud-palette-primary);", ring.Groups["body"].Value);
    }
}
