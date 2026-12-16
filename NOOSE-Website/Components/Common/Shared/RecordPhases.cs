namespace NOOSE_Website.Components.Common.Shared;

/// <summary>One part of a record page: loads off the page, then applies its result.</summary>
public sealed class RecordPart
{
    private RecordPart(Func<CancellationToken, Task<Action>> run, string? key = null)
    {
        Run = run;
        Key = key;
    }

    internal Func<CancellationToken, Task<Action>> Run { get; }

    internal string? Key { get; }

    /// <summary>Marks the part as the same slot a later reload under this key may replace.</summary>
    public RecordPart Keyed(string key) => new(Run, key);

    // the result is applied only while the guard still holds
    internal RecordPart Guarded(Func<bool> stillCurrent) => new(async ct =>
    {
        var apply = await Run(ct);
        return () =>
        {
            if (stillCurrent()) apply();
        };
    }, Key);

    public static RecordPart Of<T>(Func<CancellationToken, Task<T>> load, Action<T> apply)
        => new(async ct =>
        {
            var result = await load(ct);
            return () => apply(result);
        });
}

/// <summary>Runs the parts of a record page in parallel and drops results of superseded runs.</summary>
public sealed class RecordPhases(Func<Task> rerender) : IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _current;
    private readonly Dictionary<string, int> _latest = [];
    private bool _disposed;

    public CancellationToken Begin()
    {
        CancellationTokenSource? previous;
        CancellationTokenSource next;
        lock (_gate)
        {
            if (_disposed) return new CancellationToken(true);
            next = new CancellationTokenSource();
            previous = _current;
            _current = next;
        }

        var token = next.Token;
        Retire(previous);
        return token;
    }

    public async Task RunAsync(CancellationToken ct, params RecordPart[] parts)
    {
        if (ct.IsCancellationRequested) return;
        // keyed parts take their turn up front, so a reload started later outranks them
        var guarded = parts.Select(part => part.Key is { } key ? WithTurn(key, part) : part).ToArray();
        await Task.WhenAll(guarded.Select(part => RunPartAsync(part, ct)));
    }

    /// <summary>Reload of one part: of two runs with the same key only the newest may apply its result.</summary>
    public Task RunLatestAsync(string key, CancellationToken ct, RecordPart part) => RunAsync(ct, part.Keyed(key));

    /// <summary>Outranks every run of this key that is still loading, so its stale result is dropped.</summary>
    public void Invalidate(string key)
    {
        lock (_gate)
        {
            _latest[key] = _latest.GetValueOrDefault(key) + 1;
        }
    }

    private RecordPart WithTurn(string key, RecordPart part)
    {
        int mine;
        lock (_gate)
        {
            _latest[key] = mine = _latest.GetValueOrDefault(key) + 1;
        }

        return part.Guarded(() =>
        {
            lock (_gate)
            {
                return _latest[key] == mine;
            }
        });
    }

    public void Dispose()
    {
        CancellationTokenSource? last;
        lock (_gate)
        {
            _disposed = true;
            last = _current;
            _current = null;
        }

        Retire(last);
    }

    private async Task RunPartAsync(RecordPart part, CancellationToken ct)
    {
        Action apply;
        try
        {
            apply = await part.Run(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }

        if (ct.IsCancellationRequested) return;
        apply();
        if (ct.IsCancellationRequested) return;
        await rerender();
    }

    private static void Retire(CancellationTokenSource? source)
    {
        if (source is null) return;
        try
        {
            source.Cancel();
        }
        finally
        {
            source.Dispose();
        }
    }
}
