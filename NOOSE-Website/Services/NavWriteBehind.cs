using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Services;

/// <summary>Buffers navigation writes per agent and flushes them as one read-modify-write.</summary>
/// <remarks>
/// A flush runs <see cref="NavPreferencesService.FlushPendingAsync"/>, which takes the same striped agent lock and
/// writes the same cache as every direct mutation, so it cannot lose or be lost against one. The writes touch only
/// the preferences column of an existing row, through ExecuteUpdate, which never reaches the save interceptors:
/// the barrier and the audit trail see a direct write no more than a flushed one.
/// </remarks>
public sealed class NavWriteBehind(IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache,
    ILogger<NavWriteBehind> logger) : IHostedService
{
    /// <summary>Most waiting operations one agent may hold before older recents pushes are folded away.</summary>
    public const int MaxPendingPerAgent = 64;

    /// <summary>Consecutive failed flushes after which an agent's waiting operations are dropped.</summary>
    public const int MaxFailedFlushes = 5;

    private const int RecentsCap = 15;

    /// <summary>One waiting operation; the kind lets a long queue fold without changing the end state.</summary>
    internal sealed record PendingOp(Action<NavPreferences> Apply, string? RecentKey = null, string? Step = null);

    private readonly object _gate = new();
    private readonly Dictionary<string, List<PendingOp>> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _failures = new(StringComparer.Ordinal);
    private CancellationTokenSource? _stop;
    private Task? _loop;

    /// <summary>Time between two background flushes.</summary>
    public TimeSpan Quiet { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Adds an opaque operation to the end of this agent's queue; the preferences service calls it under its agent lock.</summary>
    public void Queue(string agentId, Action<NavPreferences> op) => Add(agentId, new PendingOp(op));

    internal void QueueRecent(string agentId, string recentKey, Action<NavPreferences> op)
        => Add(agentId, new PendingOp(op, RecentKey: recentKey));

    internal void QueueStep(string agentId, string step, Action<NavPreferences> op)
        => Add(agentId, new PendingOp(op, Step: step));

    private void Add(string agentId, PendingOp op)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(agentId, out var list))
            {
                _pending[agentId] = list = [];
            }
            list.Add(op);
            Compact(list);
        }
    }

    /// <summary>Folds a long list: later pushes of a key supersede earlier ones, a step is kept once, the rest is capped.</summary>
    private static void Compact(List<PendingOp> list)
    {
        if (list.Count <= MaxPendingPerAgent)
        {
            return;
        }
        var keptRecents = new HashSet<string>(StringComparer.Ordinal);
        var recentsSeen = 0;
        var steps = new HashSet<string>(StringComparer.Ordinal);
        var keep = new bool[list.Count];
        for (var i = list.Count - 1; i >= 0; i--)
        {
            var op = list[i];
            if (op.RecentKey is not null)
            {
                // newest fifteen only
                keep[i] = recentsSeen < RecentsCap && keptRecents.Add(op.RecentKey);
                recentsSeen += keep[i] ? 1 : 0;
            }
            else if (op.Step is not null)
            {
                keep[i] = steps.Add(op.Step);
            }
            else
            {
                keep[i] = true;
            }
        }
        var folded = list.Where((_, i) => keep[i]).ToList();
        if (folded.Count > MaxPendingPerAgent)
        {
            // drop oldest opaque
            var excess = folded.Count - MaxPendingPerAgent;
            folded = [.. folded.Where(o => o.RecentKey is not null || o.Step is not null)
                .Concat(folded.Where(o => o.RecentKey is null && o.Step is null).Skip(excess))];
        }
        list.Clear();
        list.AddRange(folded);
    }

    /// <summary>The operations waiting for this agent, oldest first.</summary>
    public IReadOnlyList<Action<NavPreferences>> PendingFor(string agentId)
    {
        lock (_gate)
        {
            return _pending.TryGetValue(agentId, out var list) ? [.. list.Select(o => o.Apply)] : [];
        }
    }

    internal List<PendingOp> Drain(string agentId)
    {
        lock (_gate)
        {
            return _pending.Remove(agentId, out var list) ? list : [];
        }
    }

    internal void Requeue(string agentId, List<PendingOp> ops)
    {
        if (ops.Count == 0)
        {
            return;
        }
        lock (_gate)
        {
            if (_pending.TryGetValue(agentId, out var list))
            {
                list.InsertRange(0, ops);
            }
            else
            {
                _pending[agentId] = list = ops;
            }
            Compact(list);
        }
    }

    /// <summary>Gives up on an agent's waiting operations, with one log line.</summary>
    internal void Discard(string agentId, Exception ex, string reason)
    {
        lock (_gate)
        {
            _pending.Remove(agentId);
            _failures.Remove(agentId);
        }
        logger.LogWarning(ex, "Navigation writes of one agent dropped: {Reason}", reason);
    }

    /// <summary>Writes every agent's waiting operations; one agent failing does not hold back the rest.</summary>
    public async Task FlushAsync(CancellationToken ct)
    {
        string[] agents;
        lock (_gate)
        {
            agents = [.. _pending.Keys];
        }
        var flusher = new NavPreferencesService(dbFactory, cache, this);
        foreach (var agentId in agents)
        {
            try
            {
                await flusher.FlushPendingAsync(agentId, ct);
                lock (_gate)
                {
                    _failures.Remove(agentId);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // shutdown, stay queued
                return;
            }
            catch (Exception ex)
            {
                bool giveUp;
                lock (_gate)
                {
                    _failures[agentId] = _failures.GetValueOrDefault(agentId) + 1;
                    giveUp = _failures[agentId] >= MaxFailedFlushes;
                }
                if (giveUp)
                {
                    Discard(agentId, ex, $"{MaxFailedFlushes} failed flushes");
                }
                else
                {
                    logger.LogWarning(ex, "Navigation flush failed for one agent; its writes stay queued");
                }
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _stop = new CancellationTokenSource();
        _loop = RunAsync(_stop.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_stop is not null)
        {
            await _stop.CancelAsync();
        }
        if (_loop is not null)
        {
            await _loop;
        }
        _stop?.Dispose();
        _stop = null;
        await FlushAsync(cancellationToken);
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(Quiet);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                await FlushAsync(token);
            }
        }
        catch (OperationCanceledException)
        {
            /* ignore */
        }
    }
}
