using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Financing;
using NOOSE_Website.Infrastructure.Food;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>The shared navigation counts: one count for all circuits, announced only on change.</summary>
public sealed class NavBadgeHubTests : IAsyncDisposable
{
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(250);

    private readonly INavBadgeCounts _counts = Substitute.For<INavBadgeCounts>();
    private readonly FinancingBroadcaster _financing = new();
    private readonly FoodBroadcaster _food = new();
    private readonly TipsBroadcaster _tips = new();
    private readonly NavBadgeHub _hub;
    private int _value = 2;

    public NavBadgeHubTests()
    {
        _counts.CountAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_value));
        _hub = new NavBadgeHub(_counts, _financing, _food, _tips, NullLogger<NavBadgeHub>.Instance, Window);
    }

    public async ValueTask DisposeAsync()
    {
        await _hub.StopAsync(CancellationToken.None);
        _hub.Dispose();
    }

    private static Task Settle() => Task.Delay(Window * 3);

    private int Counts(string key)
        => _counts.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(INavBadgeCounts.CountAsync)
            && (string)c.GetArguments()[0]! == key);

    [Fact]
    public async Task Circuits_asking_together_share_one_count()
    {
        await _hub.StartAsync(CancellationToken.None);

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _hub.EnsureLoadedAsync(NavBadgeHub.Financing)));

        Assert.Equal(1, Counts(NavBadgeHub.Financing));
    }

    [Fact]
    public async Task Stale_value_is_counted_again_after_thirty_seconds()
    {
        var clock = new StepClock();
        var hub = new NavBadgeHub(_counts, _financing, _food, _tips, NullLogger<NavBadgeHub>.Instance, Window, clock);
        await hub.EnsureLoadedAsync(NavBadgeHub.Tips);
        clock.Now += TimeSpan.FromSeconds(29);
        await hub.EnsureLoadedAsync(NavBadgeHub.Tips);
        Assert.Equal(1, Counts(NavBadgeHub.Tips));
        var seen = 0;
        hub.Changed += _ => seen++;

        _value = 6;
        clock.Now += TimeSpan.FromSeconds(2);
        await hub.EnsureLoadedAsync(NavBadgeHub.Tips);

        Assert.Equal(2, Counts(NavBadgeHub.Tips));
        Assert.Equal(6, hub.Count(NavBadgeHub.Tips));
        Assert.Equal(1, seen);
    }

    [Fact]
    public async Task Failed_recount_is_retried_by_the_next_ask()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new InvalidOperationException("db"));
        _food.Report();
        await Settle();
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_value));
        _value = 4;

        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);

        Assert.Equal(4, _hub.Count(NavBadgeHub.Food));
    }

    [Fact]
    public async Task Failed_recount_is_retried_by_the_next_event()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new InvalidOperationException("db"));
        _food.Report();
        await Settle();
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_value));
        _value = 5;

        _food.Report();
        await Settle();

        Assert.Equal(5, _hub.Count(NavBadgeHub.Food));
    }

    [Fact]
    public async Task Event_during_the_first_count_is_not_dropped()
    {
        await _hub.StartAsync(CancellationToken.None);
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var first = true;
        _counts.CountAsync(NavBadgeHub.Tips, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (first)
            {
                first = false;
                started.TrySetResult();
                await release.Task;
                return 1;
            }
            return 8;
        });

        var load = _hub.EnsureLoadedAsync(NavBadgeHub.Tips);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _tips.Report("t", "c");
        await Settle();
        release.SetResult();
        await load;
        await Settle();

        Assert.Equal(8, _hub.Count(NavBadgeHub.Tips));
    }

    [Fact]
    public async Task Dispose_during_the_delay_logs_nothing()
    {
        var log = Substitute.For<ILogger<NavBadgeHub>>();
        log.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var hub = new NavBadgeHub(_counts, _financing, _food, _tips, log, Window);
        await hub.StartAsync(CancellationToken.None);
        await hub.EnsureLoadedAsync(NavBadgeHub.Food);
        _food.Report();

        hub.Dispose();
        await Settle();

        Assert.DoesNotContain(log.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
    }

    private sealed class StepClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Event_burst_is_one_count()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        _value = 7;

        for (var i = 0; i < 5; i++)
        {
            _food.Report();
            await Task.Delay(20);
        }
        await Settle();

        Assert.Equal(2, Counts(NavBadgeHub.Food));
        Assert.Equal(7, _hub.Count(NavBadgeHub.Food));
    }

    [Fact]
    public async Task Event_during_the_count_is_not_lost()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            started.TrySetResult();
            await release.Task;
            return _value;
        });

        _value = 4;
        _food.Report();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        _value = 9;
        _food.Report();
        release.SetResult();
        await Settle();

        Assert.Equal(9, _hub.Count(NavBadgeHub.Food));
    }

    [Fact]
    public async Task Unchanged_count_raises_no_event()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Tips);
        var seen = 0;
        _hub.Changed += _ => Interlocked.Increment(ref seen);

        _tips.Report("t", "c");
        await Settle();

        Assert.Equal(0, seen);
        Assert.Equal(2, Counts(NavBadgeHub.Tips));
    }

    [Fact]
    public async Task Changed_count_raises_one_event_with_the_key()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Tips);
        var keys = new List<string>();
        _hub.Changed += k => { lock (keys) { keys.Add(k); } };

        _value = 3;
        _tips.Report("t", "c", TipMessageAudience.Intern);
        await Settle();

        Assert.Equal([NavBadgeHub.Tips], keys);
    }

    [Fact]
    public async Task Handler_exception_does_not_stop_the_other_handlers()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        var seen = 0;
        _hub.Changed += _ => throw new InvalidOperationException("broken");
        _hub.Changed += _ => Interlocked.Increment(ref seen);

        _value = 8;
        _food.Report();
        await Settle();

        Assert.Equal(1, seen);
    }

    [Fact]
    public async Task Failing_count_keeps_the_old_value()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        _counts.CountAsync(NavBadgeHub.Food, Arg.Any<CancellationToken>()).Returns<Task<int>>(_ => throw new InvalidOperationException("db"));

        _food.Report();
        await Settle();

        Assert.Equal(2, _hub.Count(NavBadgeHub.Food));
    }

    [Fact]
    public async Task Event_before_any_circuit_counts_nothing()
    {
        await _hub.StartAsync(CancellationToken.None);

        _financing.Report();
        await Settle();

        Assert.Equal(0, Counts(NavBadgeHub.Financing));
    }

    [Fact]
    public async Task Stopped_hub_ignores_events()
    {
        await _hub.StartAsync(CancellationToken.None);
        await _hub.EnsureLoadedAsync(NavBadgeHub.Food);
        await _hub.StopAsync(CancellationToken.None);

        _food.Report();
        await Settle();

        Assert.Equal(1, Counts(NavBadgeHub.Food));
    }
}
