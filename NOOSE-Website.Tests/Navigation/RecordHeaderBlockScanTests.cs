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
                    if (Preloaded is null) { }
                    var tags = await TagService.GetForRecordAsync(a, b);
                }
            }
            """;

        Assert.True(EveryLoadFollowsAGuardInItsMethod(code, "TagService.GetForRecordAsync"));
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
        var members = SplitMembers(razor);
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
            var name = System.Text.RegularExpressions.Regex.Match(member, @"(\w+)\s*\([^)]*\)\s*(=>|\{)").Groups[1].Value;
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

    private static bool GuardedBefore(string member, List<int> uses)
    {
        var guard = new[] { member.IndexOf("Preloaded is null", StringComparison.Ordinal), member.IndexOf("Preloaded is not null", StringComparison.Ordinal) }
            .Where(g => g >= 0).DefaultIfEmpty(-1).Min();
        return guard >= 0 && uses.All(at => guard < at);
    }

    private static List<string> SplitMembers(string razor)
    {
        var start = razor.IndexOf('{', razor.IndexOf("@code", StringComparison.Ordinal)) + 1;
        var members = new List<string>();
        var depth = 0;
        var memberStart = start;
        for (var i = start; i < razor.Length; i++)
        {
            if (razor[i] == '}' && depth == 0)
            {
                break;
            }
            depth += razor[i] == '{' ? 1 : razor[i] == '}' ? -1 : 0;
            if ((razor[i] == '}' || razor[i] == ';') && depth == 0)
            {
                members.Add(razor[memberStart..(i + 1)]);
                memberStart = i + 1;
            }
        }
        return members;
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
