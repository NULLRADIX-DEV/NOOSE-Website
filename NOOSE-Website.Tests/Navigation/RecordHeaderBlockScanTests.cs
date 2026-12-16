using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The four header blocks take the page's preloaded state and then load nothing themselves.</summary>
public sealed class RecordHeaderBlockScanTests
{
    public static TheoryData<string, string> Blocks => new()
    {
        { "TagChips", "TagService.GetForRecordAsync" },
        { "FollowButton", "WatchlistService.IsFollowedAsync" },
        { "CompromisedBadge", "AbductionService.GetForTargetAsync" },
        { "ChannelShareButton", "Shares.GetChannelsAsync" },
    };

    private static string Source(string block, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", "Common", "Shared", $"{block}.razor")));

    [Theory]
    [MemberData(nameof(Blocks))]
    public void Block_declares_the_preloaded_parameter(string block, string load)
    {
        Assert.Contains("[Parameter] public RecordHeaderState? Preloaded { get; set; }", Source(block), StringComparison.Ordinal);
        Assert.Contains(load, Source(block), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Blocks))]
    public void Block_skips_its_own_load_when_preloaded(string block, string load)
    {
        var text = Source(block);
        var code = text[text.IndexOf("@code", StringComparison.Ordinal)..];

        var guard = code.IndexOf("Preloaded is null", StringComparison.Ordinal);
        var guardNot = code.IndexOf("Preloaded is not null", StringComparison.Ordinal);
        var first = new[] { guard, guardNot }.Where(i => i >= 0).DefaultIfEmpty(-1).Min();
        var loads = AllIndexes(code, load);

        Assert.True(first >= 0, $"{block}: no Preloaded guard");
        Assert.NotEmpty(loads);
        Assert.All(loads, at => Assert.True(first < at, $"{block}: load before the Preloaded guard"));
    }

    private static List<int> AllIndexes(string text, string needle)
    {
        var result = new List<int>();
        var at = 0;
        while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
        {
            result.Add(at);
            at += needle.Length;
        }
        return result;
    }
}
