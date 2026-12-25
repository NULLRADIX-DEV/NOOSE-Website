using System.Runtime.CompilerServices;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services.Errors;

/// <summary>What one occurrence looks like, already free of names and values.</summary>
public sealed record ErrorSample(string Number, string Type, string Place, string Text, string Trace, string? Page);

/// <summary>What one number gained on one day since the last successful write.</summary>
public sealed record ErrorDelta(ErrorSample Sample, DateOnly Day, long Count, DateTime FirstSeenUtc, DateTime LastSeenUtc);

/// <summary>Counts unexpected errors in memory until the worker writes them.</summary>
public sealed class ErrorCollector(TimeProvider? clock = null)
{
    private const int MaxTypeLength = 200;
    private const int MaxPlaceLength = 300;
    private const int MaxPageLength = 120;
    private const string LogType = "Protokolleintrag";

    private static readonly AsyncLocal<int> Paused = new();
    private static readonly object Seen = new();

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private readonly Dictionary<(string Number, DateOnly Day), Slot> _pending = [];
    // keeps nothing alive
    private readonly ConditionalWeakTable<Exception, object> _counted = new();

    private sealed class Slot(ErrorSample sample, DateTime firstSeenUtc)
    {
        public ErrorSample Sample = sample;
        public long Count;
        public readonly DateTime FirstSeenUtc = firstSeenUtc;
        public DateTime LastSeenUtc = firstSeenUtc;
    }

    /// <summary>Counts one exception object once; ignored ones not at all.</summary>
    public void Record(Exception ex, string? page)
    {
        if (Paused.Value > 0 || IsIgnored(ex))
        {
            return;
        }
        var real = ErrorNumber.Unwrap(ex);
        if (IsIgnored(real) || _counted.TryGetValue(real, out _))
        {
            return;
        }

        var type = real.GetType();
        var sample = new ErrorSample(
            ErrorNumber.For(ex),
            Clip(type.FullName ?? type.Name, MaxTypeLength),
            Clip(ErrorNumber.Place(ex), MaxPlaceLength),
            ErrorText.Describe(ex),
            ErrorText.Trace(ex),
            PageOf(page));
        lock (_gate)
        {
            // second look, locked
            if (!_counted.TryGetValue(real, out _) && Add(sample))
            {
                _counted.Add(real, Seen);
            }
        }
    }

    /// <summary>Counts an error that was logged without an exception.</summary>
    public void RecordLog(string category, string template, string? page)
    {
        if (Paused.Value > 0)
        {
            return;
        }
        var sample = new ErrorSample(
            ErrorNumber.ForLog(category, template),
            LogType,
            Clip(category, MaxPlaceLength),
            Clip(ErrorText.Clean(template), ErrorRules.MaxTextLength),
            "",
            PageOf(page));
        lock (_gate)
        {
            Add(sample);
        }
    }

    /// <summary>What still has to be written, oldest first; changes nothing until <see cref="Acknowledge"/>.</summary>
    public IReadOnlyList<ErrorDelta> Snapshot()
    {
        lock (_gate)
        {
            return [.. _pending
                .OrderBy(p => p.Value.LastSeenUtc)
                .Select(p => new ErrorDelta(p.Value.Sample, p.Key.Day, p.Value.Count,
                    p.Value.FirstSeenUtc, p.Value.LastSeenUtc))];
        }
    }

    /// <summary>Takes a written delta off the pending counts.</summary>
    public void Acknowledge(ErrorDelta written)
    {
        var key = (written.Sample.Number, written.Day);
        lock (_gate)
        {
            if (!_pending.TryGetValue(key, out var slot))
            {
                return;
            }
            slot.Count -= written.Count;
            if (slot.Count <= 0)
            {
                _pending.Remove(key);
            }
        }
    }

    /// <summary>Nothing is collected in this async flow until the result is disposed.</summary>
    public static IDisposable Pause()
    {
        Paused.Value++;
        return new Resume();
    }

    internal static string Clip(string value, int max)
    {
        if (value.Length <= max)
        {
            return value;
        }
        // keep pairs whole
        return value[..(char.IsHighSurrogate(value[max - 1]) ? max - 1 : max)];
    }

    // caller holds gate
    private bool Add(ErrorSample sample)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var key = (sample.Number, UsageCollector.DayOf(now));
        if (!_pending.TryGetValue(key, out var slot))
        {
            if (IsFull(sample.Number))
            {
                return false;
            }
            slot = new Slot(sample, now);
            _pending[key] = slot;
        }
        slot.Sample = sample with { Page = sample.Page ?? slot.Sample.Page };
        slot.Count++;
        slot.LastSeenUtc = now;
        return true;
    }

    private bool IsFull(string number)
    {
        var numbers = _pending.Keys.Select(k => k.Number).ToHashSet(StringComparer.Ordinal);
        return numbers.Count >= ErrorRules.MaxPending && !numbers.Contains(number);
    }

    private static string? PageOf(string? page)
        => string.IsNullOrWhiteSpace(page) ? null : Clip(page, MaxPageLength);

    // cancelled bundles too
    private static bool IsIgnored(Exception ex)
    {
        if (ex is not AggregateException aggregate)
        {
            return ErrorRules.IsIgnored(ex);
        }
        var inner = aggregate.Flatten().InnerExceptions;
        return inner.Count > 0 && inner.All(ErrorRules.IsIgnored);
    }

    private sealed class Resume : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Paused.Value--;
        }
    }
}
