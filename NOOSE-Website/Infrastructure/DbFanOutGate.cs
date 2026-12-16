using System.Diagnostics;

namespace NOOSE_Website.Infrastructure;

/// <summary>Caps parallel fan-out queries process-wide, so cold pages cannot drain the connection pool.</summary>
/// <remarks>Leaves only: a slot holder must never wait for another slot, or a full gate deadlocks.</remarks>
public sealed class DbFanOutGate
{
    /// <summary>Production slots: a third of the default pool of 100.</summary>
    public const int DefaultSlots = 32;

    private static readonly TimeSpan SlowWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WarnEvery = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _slots;
    private readonly ILogger? _logger;
    private int _inUse;
    private int _peak;
    private long _entered;
    private long _slowWaits;
    private long _lastWarn;

    public DbFanOutGate(int slots, ILogger? logger = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slots, 1);
        Slots = slots;
        _slots = new SemaphoreSlim(slots, slots);
        _logger = logger;
        _lastWarn = Stopwatch.GetTimestamp() - Stopwatch.Frequency * (long)WarnEvery.TotalSeconds;
    }

    /// <summary>Pass-through for callers built without a gate, such as tests.</summary>
    public static DbFanOutGate Unbounded { get; } = new(int.MaxValue);

    public int Slots { get; }

    /// <summary>Leaf queries started so far.</summary>
    public long Entered => Interlocked.Read(ref _entered);

    /// <summary>Most slots ever held at once.</summary>
    public int Peak => Volatile.Read(ref _peak);

    /// <summary>Waits of a second or more for a free slot.</summary>
    public long SlowWaits => Interlocked.Read(ref _slowWaits);

    /// <summary>Runs one leaf query inside a slot; the query must not enter the gate again.</summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> query, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        await _slots.WaitAsync(ct);
        try
        {
            NoteWait(Stopwatch.GetElapsedTime(started));
            Interlocked.Increment(ref _entered);
            var held = Interlocked.Increment(ref _inUse);
            int seen;
            while (held > (seen = Volatile.Read(ref _peak))
                && Interlocked.CompareExchange(ref _peak, held, seen) != seen)
            {
            }
            try
            {
                return await query();
            }
            finally
            {
                Interlocked.Decrement(ref _inUse);
            }
        }
        finally
        {
            _slots.Release();
        }
    }

    private void NoteWait(TimeSpan waited)
    {
        if (waited < SlowWait)
        {
            return;
        }
        var count = Interlocked.Increment(ref _slowWaits);
        var now = Stopwatch.GetTimestamp();
        var last = Interlocked.Read(ref _lastWarn);
        // once a minute
        if (Stopwatch.GetElapsedTime(last, now) < WarnEvery
            || Interlocked.CompareExchange(ref _lastWarn, now, last) != last)
        {
            return;
        }
        _logger?.LogWarning(
            "Parallel queries waited {Waited} ms for a free slot; all {Slots} busy, {Count} slow waits so far, peak {Peak}",
            (int)waited.TotalMilliseconds, Slots, count, Peak);
    }
}
