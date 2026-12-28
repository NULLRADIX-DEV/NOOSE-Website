using System.Security.Claims;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Common.Nr;

/// <summary>A list whose rows a page holds: it says where they come from, how they are filtered and what a row shows.</summary>
public sealed class MemoryListKind<TRow, TFilter> : IRecordListKind<TRow, TFilter, TRow>
    where TRow : class where TFilter : class, IEquatable<TFilter>
{
    public required string EntityType { get; init; }

    public required string Plural { get; init; }

    public required string NoneFound { get; init; }

    public string NoneReleased { get; init; } = "Für Ihre Behörde wurde nichts freigegeben.";

    /// <summary>Words where there is nothing at all; null keeps the usual ones.</summary>
    public Func<(string Title, string Text)?>? Nothing { get; init; }

    public required IReadOnlyList<ListPreset> Orders { get; init; }

    public required TFilter Everything { get; init; }

    public required IReadOnlyList<FilterPreset<TFilter>> Presets { get; init; }

    public required Func<TFilter, IEnumerable<(string Name, string? Value)>> Pairs { get; init; }

    public required Func<string, TFilter> Read { get; init; }

    /// <summary>"Genauer filtern"; without it there is no button.</summary>
    public Func<TFilter, Task<TFilter?>>? Pick { get; init; }

    /// <summary>Every row of the filter, searched and ordered.</summary>
    public required Func<TFilter, string?, string, CancellationToken, Task<IReadOnlyList<TRow>>> Source { get; init; }

    /// <summary>Details of the rows about to show, never one query per row.</summary>
    public Func<IReadOnlyList<TRow>, ViewerScope, CancellationToken, Task>? Prepare { get; init; }

    /// <summary>Number behind each preset; a missing one shows none.</summary>
    public Func<Task<IReadOnlyDictionary<string, int>>>? Counts { get; init; }

    public required Func<TRow, string> Id { get; init; }

    /// <summary>A row with the order it stands in.</summary>
    public required Func<TRow, string, RowView> View { get; init; }

    private string? _order;

    public (string Title, string Text)? NothingAtAll(bool partner) => Nothing?.Invoke();

    public string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : Orders[0].Key;

    public IReadOnlyList<ListSort> Sorts(string order) => [new ListSort(order, false)];

    public IReadOnlyList<FilterPreset<TFilter>> PresetsFor(bool partner) => FilterPresets.Offered(Presets, partner);

    public IEnumerable<(string Name, string? Value)> FilterPairs(TFilter filter) => Pairs(filter);

    public TFilter ReadFilter(string query, ClaimsPrincipal user) => Read(query);

    public bool HasDetailedFilter => Pick is not null;

    public Task<TFilter?> PickAsync(TFilter current, ClaimsPrincipal user)
        => Pick is { } pick ? pick(current) : Task.FromResult<TFilter?>(null);

    public string? PrefetchKey(TFilter filter, ListRequest request) => null;

    public async Task<ListPage<TRow>> GetPageAsync(TFilter filter, ListRequest request, ViewerScope scope,
        CancellationToken cancellationToken)
    {
        _order = OrderOf(request);
        var all = await Source(filter, request.Search, _order, cancellationToken);
        var page = all.Skip(request.Skip).Take(ListRequest.Clamp(request.PageSize)).ToList();
        if (Prepare is not null)
        {
            await Prepare(page, scope, cancellationToken);
        }
        return new ListPage<TRow>(page, all.Count);
    }

    public Task<IReadOnlyList<TRow>> GetExportAsync(TFilter filter, ListRequest request, ViewerScope scope)
        => Source(filter, request.Search, OrderOf(request), CancellationToken.None);

    private string OrderOf(ListRequest request) => KnownOrder(request.Sorts.Count > 0 ? request.Sorts[0].Key : null);

    public string IdOf(TRow row) => Id(row);

    public Task<IReadOnlyDictionary<string, TRow>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyDictionary<string, TRow>>(new Dictionary<string, TRow>());

    public Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope)
        => Counts is { } counts
            ? counts()
            : Task.FromResult<IReadOnlyDictionary<string, int>>(new Dictionary<string, int>());

    public RowView ToView(TRow row, TRow? extras, bool partner) => View(row, _order ?? Orders[0].Key);
}
