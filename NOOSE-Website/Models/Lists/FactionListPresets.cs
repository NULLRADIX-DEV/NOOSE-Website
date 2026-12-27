using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Every filter of the faction list besides search and order.</summary>
public sealed record FactionListFilter(bool BadOnly = false, Classification? Classification = null, RecencyLevel? Recency = null,
    ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null)
{
    /// <summary>The query of list and export; a search under "Alle Fraktionen" reaches into the archive.</summary>
    public FactionListQuery Query(ListRequest request)
    {
        var archive = this == new FactionListFilter() && !string.IsNullOrWhiteSpace(request.Search)
            ? ArchiveFilter.Including
            : Archive;
        return new(request, archive, Classification, Recency, BadOnly, Secrecy);
    }
}

/// <summary>The presets of the faction list; counts and clicks read the same filters.</summary>
public static class FactionListPresets
{
    public const string All = "alle";

    private static readonly IReadOnlyList<FilterPreset<FactionListFilter>> Everything =
    [
        new(All, "Alle Fraktionen", new()),
        new("badfrak", "Nur Badfraks", new(BadOnly: true)),
        new("verdacht", "Alle Verdachtsfälle", new(Classification: Classification.SuspicionCase)),
        new("alt", "Veraltete Akten", new(Recency: RecencyLevel.Stale)),
        new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
    ];

    /// <summary>The presets a viewer is offered.</summary>
    public static IReadOnlyList<FilterPreset<FactionListFilter>> For(bool partner)
        => FilterPresets.Offered(Everything, partner);

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf(FactionListFilter filter, bool partner) => FilterPresets.KeyOf(For(partner), filter);
}

/// <summary>The orders under "Ordnen"; the most dangerous stand first, as before.</summary>
public static class FactionListOrders
{
    public const string Default = "gefahr";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Die gefährlichsten zuerst"),
        new("neu", "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("stand", "Am längsten nicht gepflegt"),
        new("mitglieder", "Die größten zuerst"),
    ];

    /// <summary>A known key, else the default.</summary>
    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    /// <summary>The sort of an order key; the newest change needs none.</summary>
    public static IReadOnlyList<ListSort> Sorts(string key) => Known(key) switch
    {
        "neu" => [],
        "name" => [new ListSort("name", false)],
        "stand" => [new ListSort("aeltesterstand", false)],
        "mitglieder" => [new ListSort("mitglieder", true)],
        _ => [new ListSort("gefaehrdung", true)],
    };

    /// <summary>The first request of the list as it opens, which the prefetch warms.</summary>
    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}
