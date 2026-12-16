namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Delays a search and lets only the newest input publish its result.</summary>
public sealed class SearchDebounce(TimeSpan delay, TimeProvider? time = null) : IDisposable
{
    private readonly Lock _gate = new();
    private CancellationTokenSource? _current;
    private bool _disposed;

    /// <summary>Cancels the previous run and returns the token of the new one.</summary>
    public CancellationToken Begin()
    {
        CancellationTokenSource? old;
        CancellationToken token;
        lock (_gate)
        {
            old = _current;
            _current = _disposed ? null : new CancellationTokenSource();
            token = _current?.Token ?? new CancellationToken(true);
        }
        // outside the lock: cancel callbacks run synchronously
        Release(old);
        return token;
    }

    /// <summary>Waits the delay; false when a newer run began meanwhile.</summary>
    public async Task<bool> WaitAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, time ?? TimeProvider.System, ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        return IsCurrent(ct);
    }

    /// <summary>True while the token belongs to the newest, uncancelled run.</summary>
    public bool IsCurrent(CancellationToken token)
    {
        lock (_gate)
        {
            return !_disposed && !token.IsCancellationRequested && _current is not null && _current.Token == token;
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? old;
        lock (_gate)
        {
            _disposed = true;
            old = _current;
            _current = null;
        }
        Release(old);
    }

    private static void Release(CancellationTokenSource? source)
    {
        source?.Cancel();
        source?.Dispose();
    }
}
