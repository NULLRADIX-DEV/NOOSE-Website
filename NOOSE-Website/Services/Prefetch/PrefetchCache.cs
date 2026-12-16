using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Services.Prefetch;

/// <summary>Warmed loads of one circuit: taken once, kept seconds, bound to viewer and partner releases.</summary>
public sealed partial class PrefetchCache(PartnerReleaseGeneration partnerRelease, TimeProvider clock) : IDisposable
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromSeconds(8);

    public const int Capacity = 8;

    public const int MaxWarmPaths = 32;

    private readonly Lock _gate = new();
    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, DateTimeOffset> _warmedAt = new(StringComparer.Ordinal);
    private bool _disposed;

    private sealed record Entry(string Key, ViewerScope Viewer, long Generation, DateTimeOffset PutAt, Task Value);

    /// <summary>Entries held right now.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Whether a path from the browser is a plain local path without query, fragment or escapes.</summary>
    public static bool IsPlainPath(string? path) => path is not null && PlainPath().IsMatch(path);

    [GeneratedRegex(@"^/[a-z0-9][a-z0-9/_-]{0,127}\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlainPath();

    /// <summary>Starts the load and keeps its task under the key for this viewer.</summary>
    public void Put<T>(string key, ViewerScope viewer, Func<Task<T>> load)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
        }
        // read before loading
        var generation = partnerRelease.Value;
        Task<T> task;
        try
        {
            task = load();
        }
        catch (Exception)
        {
            return;
        }
        if (task.IsFaulted || task.IsCanceled)
        {
            _ = task.Exception;
            return;
        }
        var entry = new Entry(key, viewer, generation, clock.GetUtcNow(), task);
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            Prune();
            _entries.RemoveAll(e => e.Key == key);
            while (_entries.Count >= Capacity)
            {
                _entries.RemoveAt(0);
            }
            _entries.Add(entry);
        }
        task.ContinueWith(t =>
        {
            _ = t.Exception;
            lock (_gate)
            {
                _entries.Remove(entry);
            }
        }, CancellationToken.None, TaskContinuationOptions.NotOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>Takes the entry once; a miss when it expired, failed, or the viewer or partner releases changed.</summary>
    public bool TryTake<T>(string key, ViewerScope viewer, [MaybeNullWhen(false)] out Task<T> value)
    {
        value = null;
        Entry? entry;
        lock (_gate)
        {
            entry = _entries.Find(e => e.Key == key);
            if (entry is null)
            {
                return false;
            }
            _entries.Remove(entry);
        }
        if (entry.Value is not Task<T> task || task.IsFaulted || task.IsCanceled
            || clock.GetUtcNow() - entry.PutAt >= Lifetime
            || entry.Viewer != viewer
            || entry.Generation != partnerRelease.Value)
        {
            return false;
        }
        value = task;
        return true;
    }

    /// <summary>The warmed result under the key, or a fresh load when there is none or it failed.</summary>
    public async Task<T> TakeOrLoadAsync<T>(string? key, ViewerScope viewer, Func<CancellationToken, Task<T>> load,
        CancellationToken ct)
    {
        if (key is not null && TryTake<T>(key, viewer, out var warmed))
        {
            try
            {
                return await warmed.WaitAsync(ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                /* ignore */
            }
        }
        return await load(ct);
    }

    /// <summary>Allows one warm per path within the lifetime, for a bounded set of paths.</summary>
    public bool TryBeginWarm(string path)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            foreach (var (stale, _) in _warmedAt.Where(w => now - w.Value >= Lifetime).ToList())
            {
                _warmedAt.Remove(stale);
            }
            if (_disposed || _warmedAt.ContainsKey(path) || _warmedAt.Count >= MaxWarmPaths)
            {
                return false;
            }
            _warmedAt[path] = now;
            return true;
        }
    }

    /// <summary>Drops every entry unless the navigation is a link click; code navigates after a write.</summary>
    public void Navigating(bool linkClick)
    {
        if (linkClick)
        {
            return;
        }
        // rate limit stays
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    /// <summary>Drops every entry.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _warmedAt.Clear();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _entries.Clear();
            _warmedAt.Clear();
        }
    }

    private void Prune()
    {
        var now = clock.GetUtcNow();
        _entries.RemoveAll(e => now - e.PutAt >= Lifetime);
    }
}
