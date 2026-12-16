using System.Collections.Concurrent;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Financing;
using NOOSE_Website.Infrastructure.Food;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <summary>Source queries of the viewer-independent navigation counts.</summary>
public interface INavBadgeCounts
{
    /// <summary>Open items behind one shared badge key.</summary>
    Task<int> CountAsync(string badgeKey, CancellationToken cancellationToken = default);
}

/// <summary>Counts the shared badges in a scope of their own, as the hub outlives every request.</summary>
public sealed class NavBadgeCounts(IServiceScopeFactory scopes) : INavBadgeCounts
{
    public async Task<int> CountAsync(string badgeKey, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        return badgeKey switch
        {
            NavBadgeHub.Financing => await services.GetRequiredService<IFinancingService>().GetOpenCountAsync(cancellationToken),
            NavBadgeHub.Food => await services.GetRequiredService<IFoodService>().GetOpenCountAsync(cancellationToken),
            NavBadgeHub.Tips => await services.GetRequiredService<ITipService>().GetOpenCountAsync(cancellationToken),
            _ => 0
        };
    }
}

/// <summary>Counts the viewer-independent navigation badges once for all circuits and announces a changed value.</summary>
public sealed class NavBadgeHub : IHostedService, IDisposable
{
    public const string Financing = "financing";
    public const string Food = "food";
    public const string Tips = "tips";

    private static readonly TimeSpan DefaultWindow = TimeSpan.FromMilliseconds(250);

    /// <summary>A held value older than this is counted again when a circuit asks for it.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(30);

    private readonly INavBadgeCounts _counts;
    private readonly FinancingBroadcaster _financing;
    private readonly FoodBroadcaster _food;
    private readonly TipsBroadcaster _tips;
    private readonly ILogger<NavBadgeHub> _logger;
    private readonly TimeSpan _window;
    private readonly ConcurrentDictionary<string, int> _values = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _loadedAt = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _dirty = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);
    private readonly HashSet<string> _again = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _stop = new();
    private bool _subscribed;

    public NavBadgeHub(INavBadgeCounts counts, FinancingBroadcaster financing, FoodBroadcaster food,
        TipsBroadcaster tips, ILogger<NavBadgeHub> logger, TimeSpan? window = null, TimeProvider? clock = null)
    {
        _counts = counts;
        _financing = financing;
        _food = food;
        _tips = tips;
        _logger = logger;
        _window = window ?? DefaultWindow;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Fired with the badge key after a shared count changed its value.</summary>
    public event Action<string>? Changed;

    /// <summary>Whether the hub holds this key.</summary>
    public static bool Owns(string? badgeKey) => badgeKey is Financing or Food or Tips;

    /// <summary>The last counted value, 0 until loaded.</summary>
    public int Count(string badgeKey) => _values.GetValueOrDefault(badgeKey);

    private bool Fresh(string badgeKey)
        => _values.ContainsKey(badgeKey) && !_dirty.ContainsKey(badgeKey)
            && _clock.GetUtcNow() - _loadedAt.GetValueOrDefault(badgeKey) < MaxAge;

    /// <summary>Counts the key on first use or when the held value is old or doubtful; otherwise reads it.</summary>
    public async Task EnsureLoadedAsync(string badgeKey)
    {
        if (Fresh(badgeKey))
        {
            return;
        }
        var gate = GateOf(badgeKey);
        await gate.WaitAsync();
        var changed = false;
        try
        {
            if (Fresh(badgeKey))
            {
                return;
            }
            var had = _values.TryGetValue(badgeKey, out var old);
            int fresh;
            try
            {
                fresh = await _counts.CountAsync(badgeKey);
            }
            catch (Exception ex) when (had)
            {
                /* best effort */
                _dirty[badgeKey] = true;
                _logger.LogWarning(ex, "Navigations-Zähler {Badge} konnte nicht neu gezählt werden.", badgeKey);
                return;
            }
            Store(badgeKey, fresh);
            changed = had && old != fresh;
        }
        finally
        {
            gate.Release();
        }
        if (changed)
        {
            Raise(badgeKey);
        }
    }

    // under gate
    private void Store(string badgeKey, int value)
    {
        _values[badgeKey] = value;
        _loadedAt[badgeKey] = _clock.GetUtcNow();
        _dirty.TryRemove(badgeKey, out _);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_subscribed)
        {
            _subscribed = true;
            _financing.Modified += OnFinancing;
            _food.Modified += OnFood;
            _tips.Modified += OnTips;
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Unsubscribe();
        _stop.Cancel();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        Unsubscribe();
        // wake pump quietly
        _stop.Cancel();
    }

    private void Unsubscribe()
    {
        if (!_subscribed)
        {
            return;
        }
        _subscribed = false;
        _financing.Modified -= OnFinancing;
        _food.Modified -= OnFood;
        _tips.Modified -= OnTips;
    }

    private SemaphoreSlim GateOf(string badgeKey) => _gates.GetOrAdd(badgeKey, _ => new SemaphoreSlim(1, 1));

    private void OnFinancing() => Schedule(Financing);

    private void OnFood() => Schedule(Food);

    private void OnTips(string tipId, string caseNumber, Models.Enums.TipMessageAudience? audience) => Schedule(Tips);

    // trailing recount
    private void Schedule(string badgeKey)
    {
        lock (_lock)
        {
            if (!_running.Add(badgeKey))
            {
                _again.Add(badgeKey);
                return;
            }
        }
        _ = Task.Run(() => PumpAsync(badgeKey));
    }

    private async Task PumpAsync(string badgeKey)
    {
        try
        {
            while (true)
            {
                await Task.Delay(_window, _stop.Token);
                lock (_lock)
                {
                    _again.Remove(badgeKey);
                }
                await RecountAsync(badgeKey);
                lock (_lock)
                {
                    if (!_again.Remove(badgeKey))
                    {
                        _running.Remove(badgeKey);
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            /* best effort */
            lock (_lock)
            {
                _running.Remove(badgeKey);
                _again.Remove(badgeKey);
            }
            if (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Navigations-Zähler {Badge} konnte nicht neu gezählt werden.", badgeKey);
            }
        }
    }

    private async Task RecountAsync(string badgeKey)
    {
        var gate = GateOf(badgeKey);
        await gate.WaitAsync(_stop.Token);
        var changed = false;
        try
        {
            // not loaded
            if (!_values.TryGetValue(badgeKey, out var old))
            {
                return;
            }
            try
            {
                var fresh = await _counts.CountAsync(badgeKey, _stop.Token);
                Store(badgeKey, fresh);
                changed = old != fresh;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                /* best effort */
                _dirty[badgeKey] = true;
                _logger.LogWarning(ex, "Navigations-Zähler {Badge} konnte nicht neu gezählt werden.", badgeKey);
            }
        }
        finally
        {
            gate.Release();
        }
        if (changed)
        {
            Raise(badgeKey);
        }
    }

    // isolate handlers
    private void Raise(string badgeKey)
    {
        var handlers = Changed;
        if (handlers is null)
        {
            return;
        }
        foreach (var handler in handlers.GetInvocationList().Cast<Action<string>>())
        {
            try
            {
                handler(badgeKey);
            }
            catch (Exception ex)
            {
                /* best effort */
                _logger.LogWarning(ex, "Ein Zähler-Abonnent ist beim Badge {Badge} fehlgeschlagen.", badgeKey);
            }
        }
    }
}
