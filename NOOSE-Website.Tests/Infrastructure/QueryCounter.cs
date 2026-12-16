using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Counts executed commands and reads.</summary>
public sealed class QueryCounter : DbCommandInterceptor
{
    private int _commands;
    private long _rowsRead;
    private readonly ConcurrentQueue<string> _texts = new();

    /// <summary>Commands since reset.</summary>
    public int Commands => Volatile.Read(ref _commands);

    /// <summary>Reads minus one per reader; an early-closed reader counts one short.</summary>
    public long RowsRead => Interlocked.Read(ref _rowsRead);

    /// <summary>The SQL of every counted command, in execution order.</summary>
    public IReadOnlyCollection<string> CommandTexts => _texts.ToArray();

    public void Reset()
    {
        _texts.Clear();
        Interlocked.Exchange(ref _commands, 0);
        Interlocked.Exchange(ref _rowsRead, 0);
    }

    /// <summary>A factory over the context's shared connection with this counter attached.</summary>
    public IDbContextFactory<AppDbContext> FactoryFor(SqliteTestContext ctx)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>(ctx.Options)
            .UseSqlite(ctx.Connection)
            .AddInterceptors(this)
            .Options;
        return new TestDbContextFactory(options);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Count(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Count(command);
        return new(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result)
    {
        Count(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Count(command);
        return new(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result)
    {
        Count(command);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Count(command);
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

    private void Count(DbCommand command)
    {
        Interlocked.Increment(ref _commands);
        _texts.Enqueue(command.CommandText);
    }

    // final read excluded
    private void AddRows(DataReaderClosingEventData eventData)
        => Interlocked.Add(ref _rowsRead, Math.Max(0, eventData.ReadCount - 1));
}
