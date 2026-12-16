namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>A clock moved only by the test.</summary>
public sealed class ManualTime : TimeProvider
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

    /// <summary>Waits until a timer is armed.</summary>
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
        List<ManualTimer> due;
        lock (_timers)
        {
            _now += by;
            due = _timers.Where(t => !t.Disposed && !t.Fired && t.Due <= _now).ToList();
        }
        due.ForEach(t => t.Fire());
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
