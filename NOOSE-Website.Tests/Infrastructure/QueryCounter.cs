using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Counts commands and rows read, as reported when readers close.</summary>
public sealed class QueryCounter : DbCommandInterceptor
{
    private int _commands;
    private long _rowsRead;
    private readonly ConcurrentQueue<string> _texts = new();

    public int Commands => Interlocked.CompareExchange(ref _commands, 0, 0);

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

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Interlocked.Increment(ref _commands);
        _texts.Enqueue(command.CommandText);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commands);
        _texts.Enqueue(command.CommandText);
        return new(result);
    }

    public override InterceptionResult DataReaderClosing(DbCommand command, DataReaderClosingEventData eventData, InterceptionResult result)
    {
        Interlocked.Add(ref _rowsRead, eventData.ReadCount);
        return result;
    }

    public override ValueTask<InterceptionResult> DataReaderClosingAsync(DbCommand command, DataReaderClosingEventData eventData, InterceptionResult result)
    {
        Interlocked.Add(ref _rowsRead, eventData.ReadCount);
        return new(result);
    }
}
