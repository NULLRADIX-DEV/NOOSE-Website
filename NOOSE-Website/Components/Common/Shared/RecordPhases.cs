namespace NOOSE_Website.Components.Common.Shared;

/// <summary>One part of a record page: loads off the page, then applies its result.</summary>
public sealed class RecordPart
{
    private RecordPart(Func<CancellationToken, Task<Action>> run) => Run = run;

    internal Func<CancellationToken, Task<Action>> Run { get; }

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
        var tasks = parts.Select(part => RunPartAsync(part, ct)).ToArray();
        try
        {
            await Task.WhenAll(tasks);
        }
        catch
        {
            var failure = tasks.Select(t => t.Exception?.InnerException).FirstOrDefault(e => e is not null);
            if (failure is null) throw;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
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
