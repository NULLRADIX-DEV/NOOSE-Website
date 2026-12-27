using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using Microsoft.Extensions.DependencyInjection;

using NOOSE_Website.Components.Layout;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Guards self-hosted Roboto and the small header logo.</summary>
public partial class StaticAssetsTests
{
    private static readonly string Web = Path.GetFullPath(
        Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "NOOSE-Website"));

    private static string SourceFile([CallerFilePath] string path = "") => path;

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Web, relative));

    private static string Fonts() => Read("Components/Layout/RobotoFonts.razor");

    [GeneratedRegex(@"<link rel=""preload""[^>]*href=""@FontUrl""[^>]*>")]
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
        var total = 0;
        foreach (var file in new[] { RobotoFonts.FontPath, RobotoFonts.ExtPath })
        {
            var path = Path.Combine(Web, "wwwroot", file);
            Assert.True(File.Exists(path), file);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            total += bytes.Length;
        }

        Assert.True(total <= 150 * 1024, $"Roboto takes {total} bytes");
        var fonts = Fonts();
        Assert.Contains("font-display: swap", fonts);
        Assert.Contains("U+0000-00FF", fonts);
        Assert.Contains("U+0100-02BA", fonts);
        Assert.Contains("@font-face", fonts);
        Assert.Equal([300, 400, 500, 700], RobotoFonts.Weights);
    }

    [Fact]
    public void Font_is_preloaded_and_served_fingerprinted()
    {
        var app = Read("Components/App.razor");
        Assert.Contains("<RobotoFonts />", app);
        Assert.DoesNotContain("lib/roboto/", app);
        Assert.False(File.Exists(Path.Combine(Web, "wwwroot", "lib", "roboto", "roboto.css")), "roboto.css would revalidate");

        var fonts = Fonts();
        var preload = PreloadRegex().Match(fonts);
        Assert.True(preload.Success, "No font preload in RobotoFonts.razor");
        Assert.Contains("as=\"font\"", preload.Value);
        Assert.Contains("type=\"font/woff2\"", preload.Value);
        Assert.Contains("crossorigin", preload.Value);
        Assert.Contains("src: url({url})", fonts);
        Assert.Contains("FontUrl => Assets[FontPath]", fonts);
        Assert.Contains("Faces(Assets[ExtPath], ExtRange)", fonts);
        Assert.Contains("Faces(FontUrl, LatinRange)", fonts);
    }

    [Fact]
    public async Task Rendered_faces_and_preload_share_one_url()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .BuildServiceProvider();
        await using var renderer = new Microsoft.AspNetCore.Components.Web.HtmlRenderer(services, services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<RobotoFonts>()).ToHtmlString());

        Assert.Contains($"<link rel=\"preload\" href=\"{RobotoFonts.FontPath}\"", html);
        Assert.Single(Regex.Matches(html, "rel=\"preload\""));
        Assert.Equal(8, Regex.Matches(html, "@font-face").Count);
        Assert.True(html.LastIndexOf($"src: url({RobotoFonts.ExtPath})", StringComparison.Ordinal)
                    < html.IndexOf($"src: url({RobotoFonts.FontPath})", StringComparison.Ordinal),
            "latin must come last so it wins the shared combining marks");
        foreach (var file in new[] { RobotoFonts.FontPath, RobotoFonts.ExtPath })
        {
            var faces = Regex.Matches(html, $@"@font-face \{{[^}}]*src: url\({Regex.Escape(file)}\)[^}}]*\}}").Select(m => m.Value).ToList();
            Assert.Equal(4, faces.Count);
            Assert.All(faces, face => Assert.Contains(file == RobotoFonts.ExtPath ? "unicode-range: U+0100-02BA" : "unicode-range: U+0000-00FF", face));
            foreach (var weight in RobotoFonts.Weights)
            {
                Assert.Contains(faces, face => face.Contains($"font-weight: {weight};", StringComparison.Ordinal));
            }
        }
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
    [InlineData("Components/Layout/Shell/ShellAccount.razor")]
    [InlineData("Components/Common/Shared/PublicHeader.razor")]
    [InlineData("Components/Layout/LegalLayout.razor")]
    [InlineData("Components/Layout/PublicLayout.razor")]
    public void Headers_use_the_small_logo(string file)
        => Assert.Contains("FibIcon-128.png", Read(file));

    [Theory]
    [InlineData("Components/Account/Pages/Login.razor", "Src=\"FibIcon.png\"")]
    [InlineData("Components/Common/Shared/LinkPreview.razor", "Mark = \"FibIcon.png\"")]
    public void Login_and_link_preview_keep_the_full_logo(string file, string pinned)
    {
        var source = Read(file);
        Assert.Contains(pinned, source);
        Assert.DoesNotContain("FibIcon-128.png", source);
    }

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
        Assert.Contains("`latin-ext`", roboto);
    }

    private static (int Width, int Height) PngSize(string path)
    {
        var bytes = File.ReadAllBytes(path);
        int Be(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
        return (Be(16), Be(20));
    }
}
