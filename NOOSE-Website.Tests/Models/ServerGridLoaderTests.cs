using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Models;

/// <summary>Shared loading state of the server-paged lists.</summary>
public class ServerGridLoaderTests
{
    private static ListPage<string> Page(params string[] items) => new(items, items.Length);

    [Fact]
    public async Task Loading_is_on_during_fetch_and_off_after_with_LoadedOnce()
    {
        var loader = new ServerGridLoader<string>(() => Task.CompletedTask);
        Assert.True(loader.Loading);
        Assert.False(loader.LoadedOnce);
        var seen = false;

        var data = await loader.LoadAsync(_ =>
        {
            seen = loader.Loading;
            return Task.FromResult(Page("a", "b"));
        }, [new ListSort("x", true)]);

        Assert.True(seen);
        Assert.False(loader.Loading);
        Assert.True(loader.LoadedOnce);
        Assert.Equal(2, data.TotalItems);
        Assert.Equal(["a", "b"], data.Items);
        Assert.Equal("x", Assert.Single(loader.Sorts).Key);
    }

    [Fact]
    public async Task Only_the_newest_of_two_overlapping_loads_clears_Loading()
    {
        var loader = new ServerGridLoader<string>(() => Task.CompletedTask);
        var first = new TaskCompletionSource<ListPage<string>>();
        var second = new TaskCompletionSource<ListPage<string>>();

        var one = loader.LoadAsync(_ => first.Task);
        var two = loader.LoadAsync(_ => second.Task);

        first.SetResult(Page("old"));
        await one;
        Assert.True(loader.Loading);
        Assert.False(loader.LoadedOnce);

        second.SetResult(Page("new"));
        await two;
        Assert.False(loader.Loading);
        Assert.True(loader.LoadedOnce);
    }

    [Fact]
    public async Task A_failing_fetch_clears_Loading_and_rethrows()
    {
        var loader = new ServerGridLoader<string>(() => Task.CompletedTask);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            loader.LoadAsync(_ => throw new InvalidOperationException("boom")));

        Assert.False(loader.Loading);
        Assert.True(loader.LoadedOnce);
    }

    [Fact]
    public async Task A_redraw_after_disposal_is_swallowed()
    {
        var loader = new ServerGridLoader<string>(() => throw new ObjectDisposedException("circuit"));

        var data = await loader.LoadAsync(_ => Task.FromResult(Page("a")));

        Assert.Equal(1, data.TotalItems);
        Assert.False(loader.Loading);
    }

    [Fact]
    public async Task The_ticket_tells_whether_a_load_is_still_the_newest()
    {
        var loader = new ServerGridLoader<string>(() => Task.CompletedTask);
        var gate = new TaskCompletionSource<ListPage<string>>();
        bool? newestBefore = null;
        bool? newestAfter = null;

        var one = loader.LoadAsync(async (_, isNewest) =>
        {
            newestBefore = isNewest();
            var page = await gate.Task;
            newestAfter = isNewest();
            return page;
        });
        await loader.LoadAsync(_ => Task.FromResult(Page("b")));
        gate.SetResult(Page("a"));
        await one;

        Assert.True(newestBefore);
        Assert.False(newestAfter);
    }

    [Fact]
    public async Task Reload_without_a_grid_does_nothing()
    {
        var loader = new ServerGridLoader<string>(() => Task.CompletedTask);

        await loader.ReloadAsync(null);

        Assert.True(loader.Loading);
        Assert.False(loader.LoadedOnce);
    }
}
