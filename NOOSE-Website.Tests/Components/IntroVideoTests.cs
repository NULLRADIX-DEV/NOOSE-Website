using System.Runtime.CompilerServices;
using NOOSE_Website.Components.Pages.Changelog.Shared;

namespace NOOSE_Website.Tests.Components;

/// <summary>The intro film ships with the app and can be watched again.</summary>
public sealed class IntroVideoTests
{
    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    [Theory]
    [InlineData(IntroVideoDialog.VideoPath, 30)]
    [InlineData(IntroVideoDialog.PosterPath, 1)]
    public void Film_and_still_exist_and_stay_small(string path, int megabytes)
    {
        var file = new FileInfo(Path.Combine(Web(), "wwwroot", path));

        Assert.True(file.Exists, path);
        Assert.InRange(file.Length, 1, megabytes * 1024L * 1024L);
    }

    [Theory]
    [InlineData("Components/Layout/HelpMenu.razor")]
    [InlineData("Components/Pages/Changelog/Changelog.razor")]
    public void Film_can_be_watched_again(string page)
        => Assert.Contains("IntroVideoDialog.ShowAsync(Dialogs)", File.ReadAllText(Path.Combine(Web(), page)));

    [Fact]
    public void Film_that_opens_by_itself_waits_for_a_click()
    {
        var folder = Path.Combine(Web(), "Components", "Pages", "Changelog", "Shared");
        var film = File.ReadAllText(Path.Combine(folder, "IntroVideoDialog.razor"));

        Assert.Contains("firstTime: true", File.ReadAllText(Path.Combine(folder, "ChangelogNewsPrompt.razor")));
        Assert.Contains("\"start\", _root, _self, FirstTime", film);
        Assert.Contains("class=\"los\"", film);
        Assert.DoesNotContain("controls", film);
    }
}
