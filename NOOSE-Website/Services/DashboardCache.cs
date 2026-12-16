using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;

namespace NOOSE_Website.Services;

/// <summary>Thirty-second dashboard cache per audience.</summary>
public sealed class DashboardCache(IMemoryCache cache, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private CancellationTokenSource _generation = new();

    private sealed record Entry<T>(DateTimeOffset ExpiresAt, Lazy<Task<T>> Load)
    {
        public bool Failed => Load.IsValueCreated && Load.Value.IsCompleted && !Load.Value.IsCompletedSuccessfully;
    }

    /// <summary>Returns the cached part or loads it once.</summary>
    public async Task<T> GetOrAddAsync<T>(string part, DashboardAudience audience,
        Func<CancellationToken, Task<T>> load, CancellationToken ct)
    {
        var key = $"{part}|{audience.IsLeadership}";
        while (true)
        {
            Entry<T> entry;
            lock (_gate)
            {
                entry = cache.GetOrCreate(key, e =>
                {
                    e.AbsoluteExpirationRelativeToNow = Lifetime;
                    e.AddExpirationToken(new CancellationChangeToken(_generation.Token));
                    return new Entry<T>(clock.GetUtcNow() + Lifetime, new Lazy<Task<T>>(() => RunAsync(load)));
                })!;
                if (entry.ExpiresAt <= clock.GetUtcNow() || entry.Failed)
                {
                    cache.Remove(key);
                    continue;
                }
            }
            // callers only wait
            return await entry.Load.Value.WaitAsync(ct);
        }
    }

    /// <summary>Drops all parts.</summary>
    public void Clear()
    {
        CancellationTokenSource old;
        // swap under lock
        lock (_gate)
        {
            old = _generation;
            _generation = new CancellationTokenSource();
        }
        old.Cancel();
        old.Dispose();
    }

    private static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> load)
        => await load(CancellationToken.None);
}
