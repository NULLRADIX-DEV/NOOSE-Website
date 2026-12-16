using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Guards self-hosted Roboto and the small header logo.</summary>
public partial class StaticAssetsTests
{
    private static readonly string Web = Path.GetFullPath(
        Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "NOOSE-Website"));

    private static string SourceFile([CallerFilePath] string path = "") => path;

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Web, relative));

    private static string[] CssFonts()
        => UrlRegex().Matches(Read("wwwroot/lib/roboto/roboto.css")).Select(m => m.Groups[1].Value).Distinct().ToArray();

    [GeneratedRegex(@"src:\s*url\(([^)]+)\)")]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"<link rel=""preload""[^>]*href=""([^""]+\.woff2)""[^>]*>")]
    private static partial Regex PreloadRegex();

    [Fact]
    public void No_page_loads_google_fonts_for_the_ui()
    {
        var app = Read("Components/App.razor");
        Assert.DoesNotContain("fonts.googleapis.com", app);
        Assert.DoesNotContain("fonts.gstatic.com", app);
        Assert.Contains("fonts.googleapis.com", Read("Components/Common/Shared/ImportedDocument.razor"));
    }

    [Fact]
    public void Roboto_files_are_woff2_and_cover_umlauts()
    {
        var files = CssFonts();
        Assert.NotEmpty(files);
        long total = 0;
        foreach (var file in files)
        {
            var path = Path.Combine(Web, "wwwroot", "lib", "roboto", file);
            Assert.True(File.Exists(path), file);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            total += bytes.Length;
        }
        Assert.True(total <= 150 * 1024, $"Roboto files take {total} bytes");
        var css = Read("wwwroot/lib/roboto/roboto.css");
        Assert.Contains("font-display: swap", css);
        Assert.Contains("U+0000-00FF", css);
        Assert.Equal(4, Regex.Matches(css, "@font-face").Count);
    }

    [Fact]
    public void Preload_path_equals_css_path()
    {
        var app = Read("Components/App.razor");
        var preload = PreloadRegex().Match(app);
        Assert.True(preload.Success, "No woff2 preload in App.razor");
        Assert.Contains("as=\"font\"", preload.Value);
        Assert.Contains("type=\"font/woff2\"", preload.Value);
        Assert.Contains("crossorigin", preload.Value);
        Assert.Contains("@Assets[\"lib/roboto/roboto.css\"]", app);
        Assert.Contains("lib/roboto/" + CssFonts()[0], preload.Groups[1].Value);
        Assert.Equal("lib/roboto/" + CssFonts()[0], preload.Groups[1].Value);
    }

    [Fact]
    public void Small_logo_is_small_and_square_like_the_original()
    {
        var (width, height) = PngSize(Path.Combine(Web, "wwwroot", "FibIcon-128.png"));
        var (originalWidth, originalHeight) = PngSize(Path.Combine(Web, "wwwroot", "FibIcon.png"));
        Assert.Equal(128, width);
        Assert.Equal(originalHeight * 128 / originalWidth, height);
        Assert.True(new FileInfo(Path.Combine(Web, "wwwroot", "FibIcon-128.png")).Length < 30 * 1000);
    }

    [Theory]
    [InlineData("Components/Layout/MainLayout.razor")]
    [InlineData("Components/Common/Shared/PublicHeader.razor")]
    [InlineData("Components/Layout/LegalLayout.razor")]
    [InlineData("Components/Layout/PublicLayout.razor")]
    public void Headers_use_the_small_logo(string file)
        => Assert.Contains("FibIcon-128.png", Read(file));

    [Fact]
    public void Privacy_no_longer_claims_roboto_comes_from_google()
    {
        var text = Regex.Replace(Read("Components/Pages/Legal/Privacy.razor"), @"\s+", " ");
        Assert.DoesNotContain("„Roboto“ von den Servern von Google", text);
        Assert.Contains("„Roboto“ von unserem eigenen Server", text);
        Assert.DoesNotContain("Google beim Laden der Schriftarten (Ziffer 8)", text);
    }

    [Fact]
    public void Small_logo_is_a_public_asset() => Assert.True(PublicRoutes.IsPublic("/FibIcon-128.png"));

    [Fact]
    public void Roboto_notice_names_the_font_licence()
    {
        var notices = File.ReadAllText(Path.Combine(Web, "..", "THIRD-PARTY-NOTICES.md"));
        var roboto = notices[notices.IndexOf("## Roboto", StringComparison.Ordinal)..];
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", roboto);
        Assert.Contains("Copyright 2011 The Roboto Project Authors", roboto);
    }

    private static (int Width, int Height) PngSize(string path)
    {
        var bytes = File.ReadAllBytes(path);
        int Be(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
        return (Be(16), Be(20));
    }
}
