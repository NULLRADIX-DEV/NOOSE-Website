using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace NOOSE_Website.Infrastructure;

/// <summary>Process-wide cache for lists that change a few times a month, keyed by area and a per-area generation.</summary>
public sealed class RareData(IMemoryCache cache)
{
    /// <summary>Area names, one per cached list.</summary>
    public static class Areas
    {
        public const string Tags = "tags";
        public const string CustomFields = "customfields";
        public const string LawBooks = "lawbooks";
        public const string FinancingCatalog = "financing";
        public const string FoodCatalog = "food";
    }

    // backstop expiry
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);
    private readonly object _retireLock = new();

    private static string GenerationKey(string area) => $"rare:{area}:gen";

    /// <summary>The area's current generation; 0 until the first <see cref="Retire"/>.</summary>
    public long Generation(string area) => cache.TryGetValue(GenerationKey(area), out long g) ? g : 0;

    /// <summary>Call after the write has been saved, never before: a read in between would cache the old state.</summary>
    public void Retire(string area)
    {
        lock (_retireLock)
        {
            // counter must survive
            cache.Set(GenerationKey(area), Generation(area) + 1,
                new MemoryCacheEntryOptions { Priority = CacheItemPriority.NeverRemove });
        }
    }

    /// <summary>The area's value; two simultaneous first reads load once.</summary>
    public Task<T> GetAsync<T>(string area, Func<CancellationToken, Task<T>> load, CancellationToken ct = default)
        => GetCoreAsync($"rare:{area}:{Generation(area)}", area, load, ct);

    /// <summary>One cached part of an area.</summary>
    public Task<T> GetAsync<T>(string area, string part, Func<CancellationToken, Task<T>> load, CancellationToken ct = default)
        => GetCoreAsync($"rare:{area}:{Generation(area)}:{part}", area, load, ct);

    /// <summary>Part overload that caches only values passing the check.</summary>
    public Task<T> GetAsync<T>(string area, string part, Func<CancellationToken, Task<T>> load, Func<T, bool> keep, CancellationToken ct = default)
        => GetCoreAsync($"rare:{area}:{Generation(area)}:{part}", area, load, ct, keep);

    private async Task<T> GetCoreAsync<T>(string key, string area, Func<CancellationToken, Task<T>> load, CancellationToken ct, Func<T, bool>? keep = null)
    {
        // generation before load
        if (cache.TryGetValue(key, out T? hit) && hit is not null)
        {
            return hit;
        }

        var gate = _gates.GetOrAdd(area, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(key, out hit) && hit is not null)
            {
                return hit;
            }

            var value = await load(ct);
            if (value is not null && (keep is null || keep(value)))
            {
                cache.Set(key, value, Lifetime);
            }
            return value;
        }
        finally
        {
            gate.Release();
        }
    }
}
