namespace NOOSE_Website.Services.Usage;

/// <summary>One measured page load, already anonymous.</summary>
public readonly record struct LoadTimeSample(
    LoadTimeKind Kind, string Key, string Build, int ReadyMs, int? FirstMs, int Queries, int DbMs);

/// <summary>What one band gained since the last successful write.</summary>
public readonly record struct LoadTimeDelta(
    DateOnly Day, LoadTimeKind Kind, string Key, string Build, int Band,
    long Count, long ReadyMs, long FirstMs, long Queries, long DbMs);

/// <summary>Sums load timings in memory until the worker writes them.</summary>
public sealed class LoadTimeCollector(TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private readonly Dictionary<(DateOnly Day, LoadTimeKind Kind, string Key, string Build, int Band), Sums> _pending = [];

    private sealed class Sums
    {
        public long Count;
        public long ReadyMs;
        public long FirstMs;
        public long Queries;
        public long DbMs;
    }

    /// <summary>Counts one sample; an implausible one is dropped.</summary>
    public void Add(LoadTimeSample sample)
    {
        if (sample.ReadyMs < 0 || sample.ReadyMs > LoadTimeRules.MaxMs
            || string.IsNullOrEmpty(sample.Key) || sample.Key.Length > LoadTimeRules.MaxKeyLength
            || !Enum.IsDefined(sample.Kind))
        {
            return;
        }
        var day = UsageCollector.DayOf(_clock.GetUtcNow().UtcDateTime);
        var slot = (day, sample.Kind, sample.Key, Build(sample.Build), LoadTimeRules.BandOf(sample.ReadyMs));
        // never after ready
        var first = Math.Clamp(sample.FirstMs ?? sample.ReadyMs, 0, sample.ReadyMs);
        lock (_gate)
        {
            if (!_pending.TryGetValue(slot, out var sums))
            {
                sums = new Sums();
                _pending[slot] = sums;
            }
            sums.Count++;
            sums.ReadyMs += sample.ReadyMs;
            sums.FirstMs += first;
            sums.Queries += Math.Max(0, sample.Queries);
            sums.DbMs += Math.Max(0, sample.DbMs);
        }
    }

    /// <summary>What still has to be written; changes nothing until <see cref="Acknowledge"/>.</summary>
    public IReadOnlyList<LoadTimeDelta> Snapshot()
    {
        lock (_gate)
        {
            return [.. _pending
                .Where(p => p.Value.Count > 0)
                .Select(p => new LoadTimeDelta(p.Key.Day, p.Key.Kind, p.Key.Key, p.Key.Build, p.Key.Band,
                    p.Value.Count, p.Value.ReadyMs, p.Value.FirstMs, p.Value.Queries, p.Value.DbMs))];
        }
    }

    /// <summary>Takes a written delta off the pending sums.</summary>
    public void Acknowledge(LoadTimeDelta written)
    {
        var slot = (written.Day, written.Kind, written.Key, written.Build, written.Band);
        lock (_gate)
        {
            if (!_pending.TryGetValue(slot, out var sums))
            {
                return;
            }
            sums.Count -= written.Count;
            sums.ReadyMs -= written.ReadyMs;
            sums.FirstMs -= written.FirstMs;
            sums.Queries -= written.Queries;
            sums.DbMs -= written.DbMs;
            if (sums.Count <= 0)
            {
                _pending.Remove(slot);
            }
        }
    }

    private static string Build(string build)
        => string.IsNullOrWhiteSpace(build) ? "?" : build.Length > 20 ? build[..20] : build;
}
