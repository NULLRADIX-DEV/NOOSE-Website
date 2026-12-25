using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>A crashed page shows its error number in every shell.</summary>
public sealed class PageErrorBoundaryScanTests
{
    private static string Components([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));

    private static string Read(params string[] parts)
        => File.ReadAllText(Path.Combine(new[] { Components() }.Concat(parts).ToArray()));

    [Theory]
    [InlineData("MainLayout.razor")]
    [InlineData("PublicSiteLayout.razor")]
    [InlineData("BuergerLayout.razor")]
    [InlineData("ApplicantPortalLayout.razor")]
    [InlineData("PrintLayout.razor")]
    public void Layout_wraps_the_body_in_the_page_boundary(string layout)
        => Assert.Matches(new Regex(@"<PageErrorBoundary[^>]*>\s*@Body\s*</PageErrorBoundary>"), Read("Layout", layout));

    [Fact]
    public void No_layout_uses_the_bare_boundary()
    {
        var files = Directory.GetFiles(Path.Combine(Components(), "Layout"), "*.razor");

        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.DoesNotContain("<ErrorBoundary", File.ReadAllText(f), StringComparison.Ordinal));
    }

    [Fact]
    public void Error_page_shows_the_number()
        => Assert.Contains("ErrorNumber.For", Read("Pages", "Error.razor"), StringComparison.Ordinal);

    [Fact]
    public void Notice_says_the_fixed_texts()
    {
        var notice = Read("Common", "Shared", "ErrorNotice.razor");

        Assert.Contains("Das hat nicht geklappt, der Fehler wurde festgehalten.", notice, StringComparison.Ordinal);
        Assert.Contains("Nummer <b>@Number</b>", notice, StringComparison.Ordinal);
    }
}
