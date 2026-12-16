namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Folds reload requests into one reload per quiet window.</summary>
public sealed class LiveReload(TimeSpan quiet, Func<Task> reload, TimeProvider? time = null) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private ITimer? _timer;
    private bool _running;
    private bool _again;
    private bool _disposed;

    /// <summary>Asks for a reload; bursts collapse into one.</summary>
    public void Request()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            if (_running)
            {
                _again = true;
                return;
            }
            Arm();
        }
    }

    // caller holds gate
    private void Arm()
    {
        if (_timer is not null)
        {
            return;
        }
        _timer = _time.CreateTimer(_ => _ = RunAsync(), null, quiet, Timeout.InfiniteTimeSpan);
    }

    private async Task RunAsync()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            if (_disposed || _running)
            {
                return;
            }
            _running = true;
            _again = false;
        }

        try
        {
            await reload();
        }
        catch
        {
            /* ignore */
        }
        finally
        {
            lock (_gate)
            {
                _running = false;
                if (_again && !_disposed)
                {
                    _again = false;
                    Arm();
                }
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
