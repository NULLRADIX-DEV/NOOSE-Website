using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Every filter of the people list besides search and order.</summary>
public sealed record PersonListFilter(Classification? Classification = null, RecencyLevel? Recency = null,
    ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null, KeeperFilter? Keeper = null,
    bool Wanted = false)
{
    /// <summary>The query of list and export; a search under "Alle Akten" reaches into the archive.</summary>
    /// <remarks>Any other preset or combination keeps narrowing the search; address and saved views keep the chosen filter.</remarks>
    public PersonListQuery Query(ListRequest request, string? actingAgentId)
    {
        var archive = this == new PersonListFilter() && !string.IsNullOrWhiteSpace(request.Search)
            ? ArchiveFilter.Including
            : Archive;
        return new(request, archive, Classification, Recency, Keeper, actingAgentId, Secrecy, Wanted ? true : null);
    }
}

/// <summary>One entry under "Zeigen".</summary>
public sealed record PersonPreset(string Key, string Label, PersonListFilter Filter, bool InternalOnly = false);

/// <summary>The presets of the people list; counts and clicks read the same filters.</summary>
public static class PersonListPresets
{
    public const string All = "alle";

    private static readonly PersonPreset[] Everything =
    [
        new(All, "Alle Akten", new()),
        new("meine", "Nur meine Akten", new(Keeper: KeeperFilter.Mine), InternalOnly: true),
        new("fahndung", "Alle zur Fahndung", new(Wanted: true), InternalOnly: true),
        new("verdacht", "Alle Verdachtsfälle", new(Classification: Classification.SuspicionCase)),
        new("pruef", "Alle Prüffälle", new(Classification: Classification.ReviewCase)),
        new("ohne", "Akten ohne Aktenführung", new(Keeper: KeeperFilter.Unkept), InternalOnly: true),
        new("alt", "Veraltete Akten", new(Recency: RecencyLevel.Stale)),
        new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
    ];

    /// <summary>The presets a viewer is offered.</summary>
    public static IReadOnlyList<PersonPreset> For(bool partner)
        => partner ? Everything.Where(p => !p.InternalOnly).ToList() : Everything;

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf(PersonListFilter filter, bool partner)
        => For(partner).FirstOrDefault(p => p.Filter == filter)?.Key;
}

/// <summary>The orders under "Ordnen".</summary>
public static class PersonListOrders
{
    public const string Default = "neu";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Die neuesten zuerst"),
        new("gefahr", "Die gefährlichsten zuerst"),
        new("name", "Von A bis Z"),
    ];

    /// <summary>A known key, else the default.</summary>
    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    /// <summary>The sort of an order key.</summary>
    public static IReadOnlyList<ListSort> Sorts(string key) => Known(key) switch
    {
        "gefahr" => [new ListSort("gefaehrdung", true)],
        "name" => [new ListSort("name", false)],
        _ => [new ListSort("zuletzt", true)],
    };

    /// <summary>The first request of the list as it opens, which the prefetch warms.</summary>
    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}
