using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Components;

/// <summary>Latest-input-wins behaviour of the search delay helper.</summary>
public class SearchDebounceTests
{
    [Fact]
    public async Task Latest_input_wins()
    {
        using var debounce = new SearchDebounce(TimeSpan.FromMilliseconds(50));
        var first = debounce.Begin();
        var second = debounce.Begin();
        var third = debounce.Begin();

        Assert.False(debounce.IsCurrent(first));
        Assert.False(debounce.IsCurrent(second));
        Assert.True(debounce.IsCurrent(third));
        Assert.False(await debounce.WaitAsync(first));
        Assert.False(await debounce.WaitAsync(second));
        Assert.True(await debounce.WaitAsync(third));
    }

    [Fact]
    public async Task Cancelled_run_never_publishes()
    {
        using var debounce = new SearchDebounce(TimeSpan.FromMilliseconds(200));
        var old = debounce.Begin();
        var waiting = debounce.WaitAsync(old);
        debounce.Begin();

        Assert.False(await waiting);
        Assert.False(debounce.IsCurrent(old));
    }

    [Fact]
    public async Task Delay_is_respected_and_cancellable()
    {
        using var debounce = new SearchDebounce(TimeSpan.FromMilliseconds(300));
        var token = debounce.Begin();
        var started = DateTime.UtcNow;
        Assert.True(await debounce.WaitAsync(token));
        Assert.True(DateTime.UtcNow - started >= TimeSpan.FromMilliseconds(250));

        var pending = debounce.WaitAsync(debounce.Begin());
        debounce.Dispose();
        Assert.False(await pending);
    }
}
