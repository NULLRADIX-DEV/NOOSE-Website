using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Every filter of the operation list besides search and order.</summary>
public sealed record OperationListFilter(OperationPhase? Phase = null, bool Mine = false, OperationStatus? Status = null,
    Classification? Classification = null, RecencyLevel? Recency = null, ArchiveFilter Archive = ArchiveFilter.Active,
    DocumentClassification? Secrecy = null)
{
    /// <summary>The query of list and export; a search under "Alle Operationen" reaches into the archive.</summary>
    public OperationListQuery Query(ListRequest request, string? actingAgentId)
    {
        var archive = this == new OperationListFilter() && !string.IsNullOrWhiteSpace(request.Search)
            ? ArchiveFilter.Including
            : Archive;
        // "mine" without an id finds nothing
        return new(request, archive, Status, Classification, Recency, Secrecy, Phase,
            Mine ? actingAgentId ?? string.Empty : null);
    }
}

/// <summary>The presets of the operation list; counts and clicks read the same filters.</summary>
public static class OperationListPresets
{
    public const string All = "alle";

    private static readonly IReadOnlyList<FilterPreset<OperationListFilter>> Everything =
    [
        new(All, "Alle Operationen", new()),
        new("laeuft", "Alles, was geplant ist oder läuft", new(Phase: OperationPhase.Open)),
        new("meine", "Nur meine Operationen", new(Mine: true), InternalOnly: true),
        new("fertig", "Alles Abgeschlossene", new(Phase: OperationPhase.Closed)),
    ];

    /// <summary>The presets a viewer is offered.</summary>
    public static IReadOnlyList<FilterPreset<OperationListFilter>> For(bool partner)
        => FilterPresets.Offered(Everything, partner);

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf(OperationListFilter filter, bool partner) => FilterPresets.KeyOf(For(partner), filter);
}

/// <summary>The orders under "Ordnen"; what is planned or running always stands first.</summary>
public static class OperationListOrders
{
    public const string Default = "neu";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Nach Datum"),
        new("name", "Von A bis Z"),
    ];

    /// <summary>A known key, else the default.</summary>
    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    /// <summary>The sort of an order key.</summary>
    public static IReadOnlyList<ListSort> Sorts(string key)
        => [new ListSort("phase", false), Known(key) == "name" ? new ListSort("titel", false) : new ListSort("datum", true)];

    /// <summary>The first request of the list as it opens, which the prefetch warms.</summary>
    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}

/// <summary>The two groups of the operation list.</summary>
public static class OperationGroups
{
    public const string Open = "Jetzt und als Nächstes";

    public const string Past = "Vorbei";

    public static bool IsOpen(OperationStatus status) => status is OperationStatus.Planned or OperationStatus.Running;

    public static string Of(OperationStatus status) => IsOpen(status) ? Open : Past;
}
