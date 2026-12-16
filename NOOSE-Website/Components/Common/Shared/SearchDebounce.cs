namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Delays a search and lets only the newest input publish its result.</summary>
public sealed class SearchDebounce(TimeSpan delay) : IDisposable
{
    private readonly Lock _gate = new();
    private CancellationTokenSource? _current;
    private bool _disposed;

    /// <summary>Cancels the previous run and returns the token of the new one.</summary>
    public CancellationToken Begin()
    {
        lock (_gate)
        {
            _current?.Cancel();
            _current?.Dispose();
            if (_disposed)
            {
                return new CancellationToken(true);
            }
            _current = new CancellationTokenSource();
            return _current.Token;
        }
    }

    /// <summary>Waits the delay; false when a newer run began meanwhile.</summary>
    public async Task<bool> WaitAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct);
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
        lock (_gate)
        {
            _disposed = true;
            _current?.Cancel();
            _current?.Dispose();
            _current = null;
        }
    }
}
