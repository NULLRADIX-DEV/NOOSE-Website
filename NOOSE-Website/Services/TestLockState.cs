using NOOSE_Website.Infrastructure.Chat;

namespace NOOSE_Website.Services;

/// <summary>The circuit's own test lock, held in memory so a click decides without a query.</summary>
/// <remarks>
/// Read again on every test event of this agent, when the earliest running attempt passes its deadline plus grace,
/// and in the background after a click once the last read is older than <see cref="StaleAfter"/>. Every re-read
/// asks <see cref="ITestLockService"/>, so a lock never ends earlier than the service says. <see cref="Changed"/>
/// fires on any thread; a component marshals it with InvokeAsync.
/// </remarks>
public sealed class TestLockState(ITestLockService locks, AgentTestBroadcaster broadcaster, TimeProvider clock) : IDisposable
{
    /// <summary>A click after this long re-reads, for edits to the test itself, which send no event.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(30);

    // timer floor
    private static readonly TimeSpan MinDelay = TimeSpan.FromSeconds(1);

    // timer ceiling
    private static readonly TimeSpan MaxDelay = TimeSpan.FromDays(1);

    private readonly object _gate = new();
    private Lazy<Task>? _init;
    private string? _agentId;
    private TestLock? _current;
    private DateTimeOffset _readAt;
    private long _issued;
    private long _applied;
    private ITimer? _timer;
    private int _refreshing;
    private bool _disposed;

    /// <summary>The known lock; null when nothing is locked.</summary>
    public TestLock? Current => Volatile.Read(ref _current);

    /// <summary>The known lock changed.</summary>
    public event Action? Changed;

    /// <summary>First read of this circuit; later calls wait for the same one.</summary>
    public Task InitializeAsync(string? agentId)
    {
        Lazy<Task> init;
        lock (_gate)
        {
            init = _init ??= new Lazy<Task>(() => InitCoreAsync(agentId));
        }
        return init.Value;
    }

    /// <summary>A navigation was decided on <see cref="Current"/>; re-reads in the background once that is stale.</summary>
    public void Navigated()
    {
        if (_agentId is null || Volatile.Read(ref _disposed) || clock.GetUtcNow() - ReadAt < StaleAfter)
        {
            return;
        }
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
        {
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshAsync();
            }
            finally
            {
                Volatile.Write(ref _refreshing, 0);
            }
        });
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
        broadcaster.Modified -= OnModified;
    }

    private DateTimeOffset ReadAt
    {
        get
        {
            lock (_gate)
            {
                return _readAt;
            }
        }
    }

    private async Task InitCoreAsync(string? agentId)
    {
        lock (_gate)
        {
            if (agentId is null || _disposed)
            {
                return;
            }
            _agentId = agentId;
            // before the read
            broadcaster.Modified += OnModified;
        }
        await RefreshAsync();
    }

    /// <summary>A test of this agent started, was handed in or closed.</summary>
    private void OnModified(string assignmentId, string agentId)
    {
        if (agentId == _agentId)
        {
            _ = RefreshAsync();
        }
    }

    /// <summary>Asks the service; a slower older read never overwrites a newer one.</summary>
    private async Task RefreshAsync()
    {
        var ticket = Interlocked.Increment(ref _issued);
        var startedAt = clock.GetUtcNow();
        TestLock? fresh;
        try
        {
            fresh = await locks.GetActiveForAgentAsync(_agentId);
        }
        catch (Exception)
        {
            /* ignore */
            return;
        }

        bool changed;
        lock (_gate)
        {
            if (_disposed || ticket < _applied)
            {
                return;
            }
            _applied = ticket;
            _readAt = startedAt;
            changed = !Same(_current, fresh);
            Volatile.Write(ref _current, fresh);
            Arm(fresh?.ReleasesAt);
        }
        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>One timer for the earliest release; it re-reads rather than dropping the lock itself.</summary>
    private void Arm(DateTime? releasesAt)
    {
        _timer?.Dispose();
        _timer = null;
        if (releasesAt is not { } at)
        {
            return;
        }
        var due = at - clock.GetUtcNow().UtcDateTime;
        _timer = clock.CreateTimer(_ => _ = RefreshAsync(), null, Clamp(due), Timeout.InfiniteTimeSpan);
    }

    private static TimeSpan Clamp(TimeSpan due) => due < MinDelay ? MinDelay : due > MaxDelay ? MaxDelay : due;

    private static bool Same(TestLock? a, TestLock? b)
        => a is null ? b is null : b is not null && a.AssignmentId == b.AssignmentId && a.Keys.SequenceEqual(b.Keys);
}
