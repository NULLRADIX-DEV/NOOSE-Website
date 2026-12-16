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
    private readonly object _gate = new();
    private readonly Dictionary<string, List<Action<NavPreferences>>> _pending = new(StringComparer.Ordinal);
    private CancellationTokenSource? _stop;
    private Task? _loop;

    /// <summary>Time between two background flushes.</summary>
    public TimeSpan Quiet { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Adds an operation to the end of this agent's queue.</summary>
    public void Queue(string agentId, Action<NavPreferences> op)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(agentId, out var list))
            {
                _pending[agentId] = list = [];
            }
            list.Add(op);
        }
    }

    /// <summary>The operations waiting for this agent, oldest first.</summary>
    public IReadOnlyList<Action<NavPreferences>> PendingFor(string agentId)
    {
        lock (_gate)
        {
            return _pending.TryGetValue(agentId, out var list) ? [.. list] : [];
        }
    }

    internal List<Action<NavPreferences>> Drain(string agentId)
    {
        lock (_gate)
        {
            if (!_pending.Remove(agentId, out var list))
            {
                return [];
            }
            return list;
        }
    }

    internal void Requeue(string agentId, List<Action<NavPreferences>> ops)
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
                _pending[agentId] = ops;
            }
        }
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
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Navigation flush failed for one agent; its writes stay queued");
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
