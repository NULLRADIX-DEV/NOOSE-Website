using System.Security.Claims;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>What the head actions of an organisation list need from the list below them.</summary>
public sealed record OrgListHandle<TRow>((string Name, string? Value)[] Filters, Func<string, Task> ApplyViewAsync,
    Func<Task<IEnumerable<TRow>>> ExportRowsAsync);

/// <summary>What the list frame asks a faction, person group or party list.</summary>
public interface IOrgListKind<TRow, TFilter> where TFilter : class, IEquatable<TFilter>
{
    string EntityType { get; }

    /// <summary>"Fraktion" and the like.</summary>
    string Noun { get; }

    string Plural { get; }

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

    /// <summary>"Genauer filtern"; null when closed without a choice.</summary>
    Task<TFilter?> PickAsync(TFilter current, ClaimsPrincipal user);

    string PrefetchKey(TFilter filter, ListRequest request);

    Task<ListPage<TRow>> GetPageAsync(TFilter filter, ListRequest request, ViewerScope scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<TRow>> GetExportAsync(TFilter filter, ListRequest request, ViewerScope scope);

    string IdOf(TRow row);

    RowView ToView(TRow row, OrgRowExtras? extras, bool partner);
}
