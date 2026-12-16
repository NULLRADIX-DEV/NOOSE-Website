using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Chat;

namespace NOOSE_Website.Tests.Infrastructure;

public sealed class TaskforceChatAppendPlanTests
{
    private static TaskforceMessage M(string id) => new() { Id = id };

    private static HashSet<string> Shown(params string[] ids) => [.. ids];

    [Fact]
    public void Id_missing_from_fetch_reloads()
        => Assert.Equal(ChatAppendKind.Reload, ChatAppendPlan.Decide(Shown("a"), [M("x")], "b", 100).Kind);

    [Fact]
    public void Empty_fetch_reloads()
        => Assert.Equal(ChatAppendKind.Reload, ChatAppendPlan.Decide(Shown("a"), [], "b", 100).Kind);

    [Fact]
    public void Full_fetch_reloads()
        => Assert.Equal(ChatAppendKind.Reload, ChatAppendPlan.Decide(Shown("a"), [M("a"), M("b")], "b", 2).Kind);

    [Fact]
    public void Already_shown_id_is_ignored()
        => Assert.Equal(ChatAppendKind.Ignore, ChatAppendPlan.Decide(Shown("a", "b"), [], "b", 100).Kind);

    [Fact]
    public void Append_skips_ids_already_shown()
    {
        var (kind, added) = ChatAppendPlan.Decide(Shown("a"), [M("a"), M("b"), M("c")], "c", 100);

        Assert.Equal(ChatAppendKind.Append, kind);
        Assert.Equal(new[] { "b", "c" }, added.Select(m => m.Id).ToArray());
    }

    [Fact]
    public void Removed_id_is_not_appended_again()
    {
        // removed id no longer shown, fetch lacks it
        var (kind, added) = ChatAppendPlan.Decide(Shown("a"), [M("a"), M("c")], "b", 100);

        Assert.Equal(ChatAppendKind.Reload, kind);
        Assert.Empty(added);
    }
}
