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

    private readonly INavBadgeCounts _counts;
    private readonly FinancingBroadcaster _financing;
    private readonly FoodBroadcaster _food;
    private readonly TipsBroadcaster _tips;
    private readonly ILogger<NavBadgeHub> _logger;
    private readonly TimeSpan _window;
    private readonly ConcurrentDictionary<string, int> _values = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);
    private readonly HashSet<string> _again = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _stop = new();
    private bool _subscribed;

    public NavBadgeHub(INavBadgeCounts counts, FinancingBroadcaster financing, FoodBroadcaster food,
        TipsBroadcaster tips, ILogger<NavBadgeHub> logger, TimeSpan? window = null)
    {
        _counts = counts;
        _financing = financing;
        _food = food;
        _tips = tips;
        _logger = logger;
        _window = window ?? DefaultWindow;
    }

    /// <summary>Fired with the badge key after a shared count changed its value.</summary>
    public event Action<string>? Changed;

    /// <summary>Whether the hub holds this key.</summary>
    public static bool Owns(string? badgeKey) => badgeKey is Financing or Food or Tips;

    /// <summary>The last counted value, 0 until loaded.</summary>
    public int Count(string badgeKey) => _values.GetValueOrDefault(badgeKey);

    /// <summary>Counts the key on first use; later callers and circuits read the held value.</summary>
    public async Task EnsureLoadedAsync(string badgeKey)
    {
        if (_values.ContainsKey(badgeKey))
        {
            return;
        }
        var gate = GateOf(badgeKey);
        await gate.WaitAsync();
        try
        {
            if (!_values.ContainsKey(badgeKey))
            {
                _values[badgeKey] = await _counts.CountAsync(badgeKey);
            }
        }
        finally
        {
            gate.Release();
        }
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
        _stop.Dispose();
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
        // not loaded yet
        if (!_values.ContainsKey(badgeKey))
        {
            return;
        }
        int fresh;
        var gate = GateOf(badgeKey);
        await gate.WaitAsync(_stop.Token);
        try
        {
            fresh = await _counts.CountAsync(badgeKey, _stop.Token);
            if (_values.TryGetValue(badgeKey, out var old) && old == fresh)
            {
                return;
            }
            _values[badgeKey] = fresh;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best effort */
            _logger.LogWarning(ex, "Navigations-Zähler {Badge} konnte nicht neu gezählt werden.", badgeKey);
            return;
        }
        finally
        {
            gate.Release();
        }
        Raise(badgeKey);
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
