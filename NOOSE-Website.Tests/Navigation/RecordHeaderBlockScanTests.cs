using System.Runtime.CompilerServices;

using NOOSE_Website.Tests.Infrastructure;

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

        Assert.True(EveryLoadFollowsAGuardInItsMethod(text, load), $"{block}: a method loads without its own Preloaded guard first");
    }

    [Theory]
    [MemberData(nameof(Blocks))]
    public void Guard_check_fails_on_a_copy_without_the_guard(string block, string load)
    {
        var text = Source(block)
            .Replace("Preloaded is null", "Preloaded is X", StringComparison.Ordinal)
            .Replace("Preloaded is not null", "Preloaded is Y", StringComparison.Ordinal);

        Assert.False(EveryLoadFollowsAGuardInItsMethod(text, load));
    }

    [Fact]
    public void Guard_check_fails_when_the_guard_sits_in_another_method()
    {
        const string code = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is null) { _x = 1; }
                }

                private async Task ManageAsync()
                {
                    var tags = await TagService.GetForRecordAsync(a, b);
                }
            }
            """;

        Assert.False(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));
    }

    [Fact]
    public void Guard_check_passes_when_every_load_follows_a_guard_in_its_own_method()
    {
        const string code = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is not null) { return; }
                    var tags = await TagService.GetForRecordAsync(a, b);
                }

                private async Task ManageAsync()
                {
                    if (Preloaded is null) { var tags = await TagService.GetForRecordAsync(a, b); }
                }
            }
            """;

        Assert.True(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));
    }

    [Fact]
    public void Guard_check_fails_on_an_empty_guard_before_an_unconditional_load()
    {
        const string code = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is null) { }
                    var tags = await TagService.GetForRecordAsync(a, b);
                }
            }
            """;

        Assert.False(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));
    }

    [Fact]
    public void Guard_check_fails_when_the_preloaded_branch_does_not_return()
    {
        const string code = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is not null) { _x = Preloaded.Tags; }
                    var tags = await TagService.GetForRecordAsync(a, b);
                }
            }
            """;

        Assert.False(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));
    }

    [Theory]
    [InlineData("FollowButton", "WatchlistService.IsFollowedAsync")]
    [InlineData("CompromisedBadge", "AbductionService.GetForTargetAsync")]
    [InlineData("ChannelShareButton", "Shares.GetChannelsAsync")]
    public void Guard_check_fails_when_the_return_after_the_preloaded_branch_is_removed(string block, string load)
    {
        var text = Source(block);
        var branch = text.IndexOf("Preloaded is not null", StringComparison.Ordinal);
        var ret = text.IndexOf("return;", text.IndexOf("if (Preloaded is not null)", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(branch >= 0 && ret >= 0);
        // the first return after the check closes the preloaded branch in all three blocks
        var mutant = text.Remove(ret, "return;".Length);

        Assert.True(EveryLoadFollowsAGuardInItsMethod(text, load));
        Assert.False(EveryLoadFollowsAGuardInItsMethod(mutant, load));
    }

    [Fact]
    public void Guard_check_fails_when_a_helper_is_called_from_an_unguarded_method()
    {
        const string code = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is null) { await LoadAsync(); }
                }

                private async Task ManageAsync()
                {
                    await LoadAsync();
                }

                private async Task LoadAsync() => _t = await TagService.GetForRecordAsync(a, b);
            }
            """;

        Assert.False(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));

        const string fixedCode = """
            @code {
                protected override async Task OnInitializedAsync()
                {
                    if (Preloaded is null) { await LoadAsync(); }
                }

                private async Task ManageAsync()
                {
                    if (Preloaded is null) { await LoadAsync(); }
                }

                private async Task LoadAsync() => _t = await TagService.GetForRecordAsync(a, b);
            }
            """;
        Assert.True(EveryLoadFollowsAGuardInItsMethod(fixedCode, "TagService.GetForRecordAsync"));
    }

    /// <summary>
    /// Splits the @code block into members. A member that loads needs a Preloaded check before the load; a bare helper
    /// that only loads is fine when every member calling it has such a check before the call.
    /// </summary>
    private static bool EveryLoadFollowsAGuardInItsMethod(string razor, string load)
    {
        var members = RazorCode.SplitMembers(razor);
        var found = false;
        foreach (var member in members)
        {
            var loads = AllIndexes(member, load);
            if (loads.Count == 0)
            {
                continue;
            }
            found = true;
            if (GuardedBefore(member, loads))
            {
                continue;
            }
            var name = RazorCode.MemberName(member);
            var callers = members.Where(m => !ReferenceEquals(m, member)
                && System.Text.RegularExpressions.Regex.IsMatch(m, $@"\b{name}\s*\(")).ToList();
            if (name.Length == 0 || callers.Count == 0
                || !callers.All(c => GuardedBefore(c, AllIndexes(c, name + "(").Concat(AllIndexes(c, name + " (")).ToList())))
            {
                return false;
            }
        }
        return found;
    }

    /// <summary>
    /// Each use sits inside an <c>if (Preloaded is null)</c> block, or after an <c>if (Preloaded is not null)</c>
    /// block that ends in <c>return;</c>.
    /// </summary>
    private static bool GuardedBefore(string member, List<int> uses)
        => uses.Count > 0 && uses.All(at => IsGuardedAt(member, at));

    private static bool IsGuardedAt(string member, int at)
    {
        foreach (var (marker, inside) in new[] { ("Preloaded is null", true), ("Preloaded is not null", false) })
        {
            var from = 0;
            while ((from = member.IndexOf(marker, from, StringComparison.Ordinal)) >= 0)
            {
                from += marker.Length;
                var open = member.IndexOf('{', from);
                if (open < 0)
                {
                    break;
                }
                var depth = 0;
                var close = open;
                for (; close < member.Length; close++)
                {
                    depth += member[close] == '{' ? 1 : member[close] == '}' ? -1 : 0;
                    if (depth == 0)
                    {
                        break;
                    }
                }
                if (inside ? at > open && at < close : at > close && member[open..close].TrimEnd().EndsWith("return;", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }
        return false;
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
