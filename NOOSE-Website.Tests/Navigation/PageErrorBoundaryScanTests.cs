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

    [Theory]
    [InlineData("PublicSiteLayout.razor")]
    [InlineData("BuergerLayout.razor")]
    [InlineData("ApplicantPortalLayout.razor")]
    [InlineData("PrintLayout.razor")]
    public void Unkeyed_layouts_keep_the_page_alive(string layout)
        => Assert.Contains("<PageErrorBoundary>", Read("Layout", layout), StringComparison.Ordinal);

    [Fact]
    public void Boundary_recovers_before_the_next_page_renders()
    {
        var boundary = Read("Common", "Shared", "PageErrorBoundary.razor");

        // stays inside the method
        Assert.Matches(new Regex(@"void OnParametersSet\(\)\s*\{(?:(?!\n    \})[\s\S])*_boundary\?\.Recover\(\);"), boundary);
        Assert.DoesNotContain("OnAfterRender", boundary, StringComparison.Ordinal);
    }

    [Fact]
    public void Static_page_answers_500()
        => Assert.Matches(
            new Regex(@"HasStarted: false \} (\w+) && !\1\.AcceptsInteractiveRouting\(\)\)\s*\{\s*\1\.Response\.StatusCode = StatusCodes\.Status500InternalServerError;"),
            Read("Common", "Shared", "PageErrorBoundary.razor"));

    [Fact]
    public void No_layout_uses_the_bare_boundary()
    {
        var files = Directory.GetFiles(Path.Combine(Components(), "Layout"), "*.razor");

        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.DoesNotContain("<ErrorBoundary", File.ReadAllText(f), StringComparison.Ordinal));
    }

    [Fact]
    public void Error_page_shows_the_number()
    {
        var page = Read("Pages", "Error.razor");

        Assert.Contains("Number = ErrorNumber.For(", page, StringComparison.Ordinal);
        Assert.Contains("Nummer <b>@Number</b>", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Common", "Shared", "PageErrorBoundary.razor")]
    [InlineData("Pages", "Error.razor")]
    public void No_number_for_an_ignored_error(params string[] path)
        => Assert.Contains("ErrorRules.IsIgnored(", Read(path), StringComparison.Ordinal);

    [Fact]
    public void Error_section_is_admin_only()
        => Assert.Matches(
            new Regex(@"<AuthorizeView Policy=""@Policies\.AdminPage""[^>]*>\s*<RecordSection\s[^>]*Slug=""fehler"""),
            Read("Pages", "Admin", "Settings.razor"));

    [Fact]
    public void Error_panel_writes_the_slug_of_its_section()
    {
        var written = Regex.Match(Read("Pages", "Admin", "Shared", "ErrorOverviewPanel.razor"), @"\(""tab"", ""([^""]+)""\)");
        var section = Regex.Match(Read("Pages", "Admin", "Settings.razor"),
            @"<RecordSection\s[^>]*Slug=""([^""]+)""[^>]*>\s*<ErrorOverviewPanel\b");

        Assert.True(written.Success);
        Assert.True(section.Success);
        Assert.Equal(section.Groups[1].Value, written.Groups[1].Value);
    }

    [Fact]
    public void Notice_says_the_fixed_texts()
    {
        var notice = Read("Common", "Shared", "ErrorNotice.razor");

        Assert.Contains("Das hat nicht geklappt, der Fehler wurde festgehalten.", notice, StringComparison.Ordinal);
        Assert.Contains("Nummer <b>@Number</b>", notice, StringComparison.Ordinal);
    }
}
