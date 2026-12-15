using System.Linq.Expressions;

namespace NOOSE_Website.Services.Lists;

/// <summary>Allowlist of sortable columns for one list.</summary>
public sealed class ListSortMap<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>>> _by =
        new(StringComparer.Ordinal);

    public ListSortMap<T> Add<TKey>(string key, Expression<Func<T, TKey>> by)
    {
        _by[key] = (q, desc, first) => first
            ? (desc ? q.OrderByDescending(by) : q.OrderBy(by))
            : (desc ? ((IOrderedQueryable<T>)q).ThenByDescending(by) : ((IOrderedQueryable<T>)q).ThenBy(by));
        return this;
    }

    public bool Knows(string key) => _by.ContainsKey(key);

    /// <summary>Order by each sort in turn, then by the tie break ascending.</summary>
    public IQueryable<T> Apply(IQueryable<T> source, IReadOnlyList<ListSort> sorts, Expression<Func<T, string>> tieBreak)
    {
        var query = source;
        var first = true;
        foreach (var sort in sorts)
        {
            if (!_by.TryGetValue(sort.Key, out var apply))
                throw new ArgumentException($"Unknown sort key '{sort.Key}'.", nameof(sorts));
            query = apply(query, sort.Descending, first);
            first = false;
        }

        return first ? source.OrderBy(tieBreak) : ((IOrderedQueryable<T>)query).ThenBy(tieBreak);
    }
}
