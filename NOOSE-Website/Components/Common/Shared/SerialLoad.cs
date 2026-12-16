namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Runs one load at a time; requests during a load fold into one follow-up.</summary>
public sealed class SerialLoad(Func<Task> load)
{
    private TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _loading;
    private bool _pending;
    private bool _stopped;

    /// <summary>True while a load runs.</summary>
    public bool Loading => _loading;

    /// <summary>True when the last load failed.</summary>
    public bool Stale { get; private set; }

    /// <summary>Asks for a follow-up after the running load; false when none runs.</summary>
    public bool QueueFollowUp()
    {
        if (!_loading)
        {
            return false;
        }
        _pending = true;
        return true;
    }

    /// <summary>Ends follow-up loads.</summary>
    public void Stop() => _stopped = true;

    /// <summary>Loads now, or queues behind the running load and waits for it; true when this call loaded.</summary>
    public async Task<bool> RunAsync()
    {
        if (_loading)
        {
            _pending = true;
            await _finished.Task;
            return false;
        }
        _loading = true;
        _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            do
            {
                _pending = false;
                try
                {
                    await load();
                    Stale = false;
                }
                catch (Exception) when (_pending)
                {
                    // follow-up retries
                    Stale = true;
                }
                catch (Exception)
                {
                    Stale = true;
                    throw;
                }
            }
            while (_pending && !_stopped);
        }
        finally
        {
            _loading = false;
            _finished.SetResult();
        }
        return true;
    }
}
