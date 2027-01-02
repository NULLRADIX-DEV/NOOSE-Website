using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Tests.Models;

/// <summary>Which open case follows the one on show.</summary>
public sealed class QueueOrderTests
{
    private static readonly IReadOnlyList<QueueItem> Open = [new("a", "Erster", "/a"), new("b", "Zweiter", "/b"), new("c", "Dritter", "/c")];

    [Theory]
    [InlineData("a", "b")]
    [InlineData("c", "a")]
    [InlineData("entschieden", "a")]
    public void The_next_one_follows_and_the_end_starts_over(string current, string next)
        => Assert.Equal(next, QueueOrder.After(Open, current)!.Id);

    [Fact]
    public void Nothing_follows_the_only_one_or_an_empty_queue()
    {
        Assert.Null(QueueOrder.After([Open[0]], "a"));
        Assert.Null(QueueOrder.After([], "a"));
    }

    [Fact]
    public void A_long_name_is_cut()
        => Assert.True(QueueOrder.After([new("x", new string('x', 90), "/x")], "a")!.Name.Length <= 41);
}
