using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Counts executed commands and reads.</summary>
public sealed class QueryCounter : DbCommandInterceptor
{
    private int _commands;
    private long _rowsRead;

    /// <summary>Commands since reset.</summary>
    public int Commands => Volatile.Read(ref _commands);

    /// <summary>Reads per reader minus one, so a reader closed before its end counts one row short.</summary>
    public long RowsRead => Interlocked.Read(ref _rowsRead);

    public void Reset()
    {
        Interlocked.Exchange(ref _commands, 0);
        Interlocked.Exchange(ref _rowsRead, 0);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Interlocked.Increment(ref _commands);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commands);
        return new(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result)
    {
        Interlocked.Increment(ref _commands);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commands);
        return new(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result)
    {
        Interlocked.Increment(ref _commands);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commands);
        return new(result);
    }

    public override InterceptionResult DataReaderClosing(DbCommand command,
        DataReaderClosingEventData eventData, InterceptionResult result)
    {
        AddRows(eventData);
        return result;
    }

    public override ValueTask<InterceptionResult> DataReaderClosingAsync(DbCommand command,
        DataReaderClosingEventData eventData, InterceptionResult result)
    {
        AddRows(eventData);
        return new(result);
    }

    // final read excluded
    private void AddRows(DataReaderClosingEventData eventData)
        => Interlocked.Add(ref _rowsRead, Math.Max(0, eventData.ReadCount - 1));
}
