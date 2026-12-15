using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Infrastructure.CurrentUser;

namespace NOOSE_Website.Infrastructure.Usage;

/// <summary>Per circuit: database commands so far and the page on screen, read by the load time probe.</summary>
public sealed class LoadTimeMeter
{
    private const int MaxMarks = 16;

    private long _commands;
    private long _ticks;
    private readonly object _gate = new();
    private readonly Dictionary<int, (long Commands, long Ticks)> _marks = [];
    private readonly Queue<int> _order = new();

    /// <summary>Component type of the routed page, set by the router.</summary>
    public Type? PageType { get; set; }

    /// <summary>Counts one finished command.</summary>
    public void Add(TimeSpan duration)
    {
        Interlocked.Increment(ref _commands);
        Interlocked.Add(ref _ticks, duration.Ticks);
    }

    /// <summary>Remembers the counters at the start of measurement <paramref name="seq"/>.</summary>
    public void Mark(int seq)
    {
        var now = (Interlocked.Read(ref _commands), Interlocked.Read(ref _ticks));
        lock (_gate)
        {
            if (_marks.TryAdd(seq, now))
            {
                _order.Enqueue(seq);
            }
            else
            {
                _marks[seq] = now;
            }
            while (_order.Count > MaxMarks)
            {
                _marks.Remove(_order.Dequeue());
            }
        }
    }

    /// <summary>Commands and ms since the mark; null when it is unknown.</summary>
    public (int Commands, int DbMs)? Since(int seq)
    {
        lock (_gate)
        {
            if (!_marks.Remove(seq, out var start))
            {
                return null;
            }
            var commands = Interlocked.Read(ref _commands) - start.Commands;
            var ms = TimeSpan.FromTicks(Interlocked.Read(ref _ticks) - start.Ticks).TotalMilliseconds;
            return ((int)Math.Min(commands, int.MaxValue), (int)Math.Min(ms, int.MaxValue));
        }
    }
}

/// <summary>Counts every executed command into the meter of the circuit that ran it.</summary>
/// <remarks>Commands outside a circuit find no meter and are skipped.</remarks>
public sealed class QueryCountingInterceptor(CircuitServicesAccessor accessor) : DbCommandInterceptor
{
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Count(eventData);
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        Count(eventData);
        return ValueTask.FromResult(result);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Count(eventData);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        Count(eventData);
        return ValueTask.FromResult(result);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        Count(eventData);
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        object? result, CancellationToken cancellationToken = default)
    {
        Count(eventData);
        return ValueTask.FromResult(result);
    }

    private void Count(CommandExecutedEventData eventData)
    {
        try
        {
            accessor.Services?.GetService<LoadTimeMeter>()?.Add(eventData.Duration);
        }
        catch
        {
            /* best effort */
        }
    }
}
