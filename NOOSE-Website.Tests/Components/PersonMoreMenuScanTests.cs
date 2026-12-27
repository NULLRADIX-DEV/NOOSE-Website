using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>"Mehr" on the person record keeps every action of the old head behind its check.</summary>
public sealed class PersonMoreMenuScanTests
{
    private static string Menu([CallerFilePath] string here = "")
    {
        var page = File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..",
            "NOOSE-Website", "Components", "Pages", "People", "PersonDetail.razor")));
        var start = page.IndexOf("<MoreMenu>", StringComparison.Ordinal);
        var end = page.IndexOf("</MoreMenu>", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "no menu");
        return page[start..end];
    }

    private static string Block(string menu, string policy, string context)
    {
        var match = Regex.Match(menu,
            $@"<AuthorizeView Policy=""@Policies\.{policy}"" Context=""{context}"">[\s\S]*?</AuthorizeView>");
        Assert.True(match.Success, $"{context}: no {policy} check");
        return match.Value;
    }

    [Theory]
    [InlineData("WriteAccess", "freigabe", "<PartnerShareButton ")]
    [InlineData("WriteAccess", "bearbeiten", "/bearbeiten")]
    [InlineData("WriteAccess", "ablegen", "ArchiveAsync")]
    [InlineData("Leadership", "loeschen", "DeleteAsync")]
    [InlineData("Leadership", "alterung", "ToggleAgingAsync")]
    public void An_action_keeps_its_policy(string policy, string context, string action)
        => Assert.Contains(action, Block(Menu(), policy, context), StringComparison.Ordinal);

    [Fact]
    public void Following_tasks_and_sharing_stay_internal()
    {
        var menu = Menu();
        var start = menu.IndexOf("@if (!_isPartner)", StringComparison.Ordinal);
        var end = menu.IndexOf("Context=\"freigabe\"", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var internalOnly = menu[start..end];

        Assert.All(new[] { "<FollowButton ", "<JobCreateButton ", "<ChannelShareButton " },
            tag => Assert.Contains(tag, internalOnly, StringComparison.Ordinal));
    }

    [Fact]
    public void In_place_editing_stays_behind_its_switch()
        => Assert.Matches(@"@if \(_mayInline\)\s*\{[^}]*EditNameAsync[^}]*EditLifeStatusAsync[^}]*EditClearanceAsync", Menu());
}
