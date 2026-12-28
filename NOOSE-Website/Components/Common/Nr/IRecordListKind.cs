using System.Security.Claims;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Common.Nr;

/// <summary>What the head actions of a record list need from the list below them.</summary>
public sealed record RecordListHandle<TRow>((string Name, string? Value)[] Filters, Func<string, Task> ApplyViewAsync,
    Func<Task<IEnumerable<TRow>>> ExportRowsAsync);

/// <summary>What the list frame asks the list of a record type.</summary>
public interface IRecordListKind<TRow, TFilter, TExtras> where TFilter : class, IEquatable<TFilter> where TExtras : class
{
    string EntityType { get; }

    /// <summary>The nouns as sentences use them, "Fraktionen" and the like.</summary>
    string Plural { get; }

    /// <summary>"Dazu gibt es keine Fraktion" and the like.</summary>
    string NoneFound { get; }

    /// <summary>What a partner reads on an empty list.</summary>
    string NoneReleased { get; }

    /// <summary>Says why there is nothing where no filter is to blame; null keeps the usual words.</summary>
    (string Title, string Text)? NothingAtAll(bool partner) => null;

    IReadOnlyList<ListPreset> Orders { get; }

    /// <summary>A known order key, else the default.</summary>
    string KnownOrder(string? key);

    IReadOnlyList<ListSort> Sorts(string order);

    /// <summary>The filters of "Alle".</summary>
    TFilter Everything { get; }

    IReadOnlyList<FilterPreset<TFilter>> PresetsFor(bool partner);

    /// <summary>The filters as query pairs: written to the address, and what a saved view keeps.</summary>
    IEnumerable<(string Name, string? Value)> FilterPairs(TFilter filter);

    TFilter ReadFilter(string query, ClaimsPrincipal user);

    /// <summary>False where the side list holds every filter.</summary>
    bool HasDetailedFilter => true;

    /// <summary>"Genauer filtern"; null when closed without a choice.</summary>
    Task<TFilter?> PickAsync(TFilter current, ClaimsPrincipal user);

    /// <summary>Key of a warmed first page; null when the list is not warmed.</summary>
    string? PrefetchKey(TFilter filter, ListRequest request);

    Task<ListPage<TRow>> GetPageAsync(TFilter filter, ListRequest request, ViewerScope scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<TRow>> GetExportAsync(TFilter filter, ListRequest request, ViewerScope scope);

    string IdOf(TRow row);

    /// <summary>Row details of one page, never one query per row.</summary>
    Task<IReadOnlyDictionary<string, TExtras>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope);

    RowView ToView(TRow row, TExtras? extras, bool partner);
}
