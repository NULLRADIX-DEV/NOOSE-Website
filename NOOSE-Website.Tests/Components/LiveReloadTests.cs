using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Components;

/// <summary>Coalescing, single flight and disposal of LiveReload.</summary>
public class LiveReloadTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Burst_of_events_reloads_once()
    {
        var time = new ManualTime();
        var calls = new Calls();
        using var live = new LiveReload(Quiet, calls.RunAsync, time);

        for (var i = 0; i < 10; i++)
        {
            live.Request();
        }
        time.Advance(Quiet - TimeSpan.FromMilliseconds(1));
        Assert.Equal(0, calls.Count);

        time.Advance(TimeSpan.FromMilliseconds(1));
        await calls.WaitForAsync(1);
        time.Advance(TimeSpan.FromSeconds(10));
        await calls.IdleAsync();
        Assert.Equal(1, calls.Count);
    }

    [Fact]
    public async Task Event_during_a_reload_schedules_exactly_one_more()
    {
        var time = new ManualTime();
        var calls = new Calls { Hold = true };
        using var live = new LiveReload(Quiet, calls.RunAsync, time);

        live.Request();
        time.Advance(Quiet);
        await calls.WaitForAsync(1);

        live.Request();
        live.Request();
        live.Request();
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(1, calls.Count);
        Assert.Equal(1, calls.MaxConcurrent);

        calls.Hold = false;
        calls.Release();
        await time.WaitForTimerAsync();
        time.Advance(Quiet);
        await calls.WaitForAsync(2);
        time.Advance(TimeSpan.FromSeconds(10));
        await calls.IdleAsync();
        Assert.Equal(2, calls.Count);
        Assert.Equal(1, calls.MaxConcurrent);
    }

    [Fact]
    public async Task Dispose_cancels_a_pending_reload()
    {
        var time = new ManualTime();
        var calls = new Calls();
        var live = new LiveReload(Quiet, calls.RunAsync, time);

        live.Request();
        live.Dispose();
        time.Advance(TimeSpan.FromSeconds(10));
        live.Request();
        time.Advance(TimeSpan.FromSeconds(10));
        await calls.IdleAsync();

        Assert.Equal(0, calls.Count);
    }

    [Fact]
    public async Task Dispose_during_a_reload_schedules_nothing_more()
    {
        var time = new ManualTime();
        var calls = new Calls { Hold = true };
        var live = new LiveReload(Quiet, calls.RunAsync, time);

        live.Request();
        time.Advance(Quiet);
        await calls.WaitForAsync(1);
        live.Request();
        live.Dispose();
        calls.Hold = false;
        calls.Release();
        await calls.IdleAsync();
        time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(1, calls.Count);
    }

    [Fact]
    public async Task Reload_failure_does_not_stop_later_reloads()
    {
        var time = new ManualTime();
        var calls = new Calls { Throw = true };
        using var live = new LiveReload(Quiet, calls.RunAsync, time);

        live.Request();
        time.Advance(Quiet);
        await calls.WaitForAsync(1);
        await calls.IdleAsync();

        calls.Throw = false;
        var until = DateTime.UtcNow + Limit;
        while (calls.Count < 2)
        {
            Assert.True(DateTime.UtcNow < until, "no reload after the failure");
            live.Request();
            time.Advance(Quiet);
            await Task.Delay(5);
        }
        await calls.IdleAsync();

        Assert.True(calls.Count >= 2);
    }

    private sealed class Calls
    {
        private int _count;
        private int _running;
        private int _max;
        private SemaphoreSlim _gate = new(0);
        private readonly SemaphoreSlim _idle = new(0);

        public volatile bool Hold;
        public volatile bool Throw;
        public int Count => Volatile.Read(ref _count);
        public int MaxConcurrent => Volatile.Read(ref _max);

        public async Task RunAsync()
        {
            var now = Interlocked.Increment(ref _running);
            int seen;
            while (now > (seen = Volatile.Read(ref _max)) && Interlocked.CompareExchange(ref _max, now, seen) != seen)
            {
            }
            Interlocked.Increment(ref _count);
            try
            {
                if (Hold)
                {
                    await _gate.WaitAsync(Limit);
                }
                if (Throw)
                {
                    throw new InvalidOperationException("boom");
                }
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }

        public void Release() => _gate.Release();

        public async Task WaitForAsync(int count)
        {
            var until = DateTime.UtcNow + Limit;
            while (Count < count)
            {
                Assert.True(DateTime.UtcNow < until, "the reload never started");
                await Task.Delay(5);
            }
        }

        // wait until finished
        public async Task IdleAsync()
        {
            var until = DateTime.UtcNow + Limit;
            while (Volatile.Read(ref _running) > 0)
            {
                Assert.True(DateTime.UtcNow < until, "the reload never finished");
                await Task.Delay(5);
            }
        }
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

        public async Task WaitForTimerAsync()
        {
            var until = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (true)
            {
                lock (_timers)
                {
                    if (_timers.Any(t => !t.Disposed && !t.Fired))
                    {
                        return;
                    }
                }
                Assert.True(DateTime.UtcNow < until, "no timer was armed");
                await Task.Delay(5);
            }
        }

        public void Advance(TimeSpan by)
        {
            _now += by;
            List<ManualTimer> due;
            lock (_timers)
            {
                due = _timers.Where(t => !t.Disposed && !t.Fired && t.Due <= _now).ToList();
            }
            foreach (var timer in due)
            {
                timer.Fire();
            }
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
