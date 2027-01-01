using System.Collections.Concurrent;
using NOOSE_Website.Data.Entities.Investigations;

namespace NOOSE_Website.Services;

/// <summary>A record by type and id, as a stored FIBI text keeps it.</summary>
public sealed record RecordRef(string Type, string Id);

/// <summary>Collects the records whose names reach a FIBI answer or brief while a collection is running.</summary>
/// <remarks>Names shown in stored text; over-noting is safe.</remarks>
public sealed class NamedRecords : IDisposable
{
    // avoids threading lists
    private static readonly AsyncLocal<NamedRecords?> Current = new();

    private readonly ConcurrentDictionary<RecordRef, byte> _records = new();
    private NamedRecords? _outer;

    /// <summary>Starts a collection for the calling flow; it also feeds the one around it.</summary>
    public static NamedRecords Collect()
    {
        var named = new NamedRecords { _outer = Current.Value };
        Current.Value = named;
        return named;
    }

    /// <summary>Makes this the running collection of a flow that has none.</summary>
    public void Resume()
    {
        // feeds outer collection
        Current.Value ??= this;
    }

    /// <summary>Notes one record in the running collection.</summary>
    public static void Note(string? type, string? id) => Current.Value?.Add(type, id);

    /// <summary>Notes several records in the running collection.</summary>
    public static void Note(IEnumerable<(string Type, string Id)> records)
    {
        if (Current.Value is not { } named)
        {
            return;
        }
        foreach (var (type, id) in records)
        {
            named.Add(type, id);
        }
    }

    /// <summary>Adds a record with a clearance level or an investigation; any other type is left out.</summary>
    public void Add(string? type, string? id)
    {
        if (type is null || string.IsNullOrEmpty(id) || !(LogVisibility.IsParent(type) || type == nameof(Investigation)))
        {
            return;
        }
        _records.TryAdd(new RecordRef(type, id), 0);
        _outer?.Add(type, id);
    }

    /// <summary>What was named so far, in a stable order.</summary>
    public IReadOnlyList<RecordRef> ToList()
        => _records.Keys.OrderBy(r => r.Type, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();

    public void Dispose()
    {
        if (ReferenceEquals(Current.Value, this))
        {
            Current.Value = _outer;
        }
    }
}
