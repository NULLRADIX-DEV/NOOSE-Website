using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Protected images in lists and galleries load lazily.</summary>
public sealed partial class ImageLazyScanTests
{
    private static readonly Dictionary<string, string> Exceptions = new()
    {
        ["MyProfil.razor"] = "own profile head above the fold",
        ["EvidenceItemEditor.razor"] = "editor preview above the fold",
        ["WantedProfile.razor"] = "public profile head above the fold",
        ["Landing.razor"] = "public landing above the fold",
        ["WantedPoster.razor"] = "print view",
        ["InvestigationPrint.razor"] = "print view",
        ["ServiceIdPrint.razor"] = "print view",
        ["SlideView.razor"] = "the slide on show loads at once, its small copies stay lazy",
        ["SourcesPanel.razor"] = "single attachment preview in a record",
        ["Status.razor"] = "single attachment preview in a portal page",
        ["TipsDetail.razor"] = "single attachment preview in a record",
    };

    [Fact]
    public void Lists_and_galleries_lazy_load()
    {
        var offenders = new List<string>();
        foreach (var file in RazorFiles())
        {
            var name = Path.GetFileName(file);
            if (Exceptions.ContainsKey(name))
            {
                continue;
            }

            foreach (var tag in ProtectedImageTags(File.ReadAllText(file)))
            {
                if (!tag.Contains("loading=\"lazy\"", StringComparison.Ordinal)
                    || !tag.Contains("decoding=\"async\"", StringComparison.Ordinal))
                {
                    offenders.Add($"{name}: {Squash(tag)}");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void Exceptions_name_files_that_still_show_a_protected_image()
    {
        var byName = RazorFiles().GroupBy(Path.GetFileName).ToDictionary(g => g.Key!, g => g.ToList());

        foreach (var name in Exceptions.Keys)
        {
            Assert.True(byName.ContainsKey(name), $"{name} no longer exists");
            Assert.Contains(byName[name], f => ProtectedImageTags(File.ReadAllText(f)).Any());
        }
    }

    [Fact]
    public void Pictures_of_agents_ask_for_a_variant()
    {
        // every personnel page takes the picture from here
        var web = RazorFiles().Select(Path.GetDirectoryName).First(d => d!.Contains("Components", StringComparison.Ordinal))!;
        var root = web[..web.LastIndexOf("Components", StringComparison.Ordinal)];

        Assert.Contains("AgentAvatar.MediumUrl", File.ReadAllText(Path.Combine(root, "Models", "Personnel", "StaffWords.cs")));
    }

    [Fact]
    public void Lightboxes_keep_the_original()
    {
        foreach (var file in RazorFiles())
        {
            var text = File.ReadAllText(file);
            foreach (Match m in LightboxImage().Matches(text))
            {
                Assert.DoesNotContain("ThumbUrl", m.Value);
                Assert.DoesNotContain("MediumUrl", m.Value);
                Assert.DoesNotContain("ImageVariants", m.Value);
            }
        }
    }

    private static IEnumerable<string> ProtectedImageTags(string text)
        => ImageTag().Matches(text).Select(m => m.Value).Where(t => ProtectedSource().IsMatch(t));

    private static string Squash(string tag) => Regex.Replace(tag, @"\s+", " ");

    private static string[] RazorFiles([CallerFilePath] string here = "")
        => Directory.GetFiles(
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components")),
            "*.razor",
            SearchOption.AllDirectories);

    [GeneratedRegex("""<(?:MudImage|img)\b(?:[^>"']|"[^"]*"|'[^']*')*>""")]
    private static partial Regex ImageTag();

    [GeneratedRegex("""/dateien/|/gesucht/|RecordAvatar|AgentAvatar|ThumbUrl|MediumUrl|ImageVariants|(?:Src|src)="@(?:photo|bild|e\.ImageUrl)""")]
    private static partial Regex ProtectedSource();

    [GeneratedRegex(@"new ImageLightbox\.LightboxImage\([^;]*")]
    private static partial Regex LightboxImage();
}
