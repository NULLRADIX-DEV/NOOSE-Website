using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Components;

/// <summary>Latest-input-wins behaviour of the search delay helper.</summary>
public class SearchDebounceTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(250);

    [Fact]
    public async Task Latest_input_wins()
    {
        var time = new ManualTime();
        using var debounce = new SearchDebounce(Delay, time);
        var first = debounce.Begin();
        var second = debounce.Begin();
        var third = debounce.Begin();

        Assert.False(debounce.IsCurrent(first));
        Assert.False(debounce.IsCurrent(second));
        Assert.True(debounce.IsCurrent(third));
        Assert.False(await debounce.WaitAsync(first));
        Assert.False(await debounce.WaitAsync(second));
        var winner = debounce.WaitAsync(third);
        time.Advance(Delay);
        Assert.True(await winner);
    }

    [Fact]
    public async Task Cancelled_run_never_publishes()
    {
        var time = new ManualTime();
        using var debounce = new SearchDebounce(Delay, time);
        var old = debounce.Begin();
        var waiting = debounce.WaitAsync(old);
        debounce.Begin();

        Assert.False(await waiting);
        Assert.False(debounce.IsCurrent(old));
    }

    [Fact]
    public async Task Delay_is_respected_and_cancellable()
    {
        var time = new ManualTime();
        using var debounce = new SearchDebounce(Delay, time);
        var waiting = debounce.WaitAsync(debounce.Begin());

        time.Advance(Delay - TimeSpan.FromMilliseconds(1));
        Assert.False(waiting.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(await waiting);

        var pending = debounce.WaitAsync(debounce.Begin());
        debounce.Dispose();
        Assert.False(await pending);
    }

    [Fact]
    public void A_disposed_debounce_hands_out_cancelled_tokens()
    {
        var debounce = new SearchDebounce(Delay, new ManualTime());
        debounce.Dispose();

        var token = debounce.Begin();

        Assert.True(token.IsCancellationRequested);
        Assert.False(debounce.IsCurrent(token));
    }

    /// <summary>A clock moved only by the test.</summary>
    private sealed class ManualTime : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private TimeSpan _now = TimeSpan.Zero;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, _now + dueTime);
            lock (_timers)
            {
                _timers.Add(timer);
            }
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            List<ManualTimer> due;
            lock (_timers)
            {
                _now += by;
                due = _timers.Where(t => !t.Disposed && !t.Fired && t.Due <= _now).ToList();
            }
            due.ForEach(t => t.Fire());
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan due) : ITimer
    {
        public TimeSpan Due { get; } = due;

        public bool Fired { get; private set; }

        public bool Disposed { get; private set; }

        public void Fire()
        {
            Fired = true;
            callback(state);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
