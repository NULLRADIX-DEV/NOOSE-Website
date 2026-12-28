using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>The filters of the drug route list.</summary>
public sealed record DrugRouteListFilter(ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null)
{
    public DrugRouteListQuery Query(ListRequest request) => new(request, Archive, Secrecy: Secrecy);
}

/// <summary>The entries under "Zeigen" of the drug route list.</summary>
public static class DrugRouteListPresets
{
    public const string All = "alle";

    public static IReadOnlyList<FilterPreset<DrugRouteListFilter>> For(bool partner)
        => FilterPresets.Offered<DrugRouteListFilter>(
        [
            new(All, "Alle Routen", new()),
            new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
        ], partner);
}

/// <summary>The orders under "Ordnen"; by ware the rows stand under a heading per ware.</summary>
public static class DrugRouteListOrders
{
    public const string Default = "ware";

    /// <summary>Sort key whose rows are grouped.</summary>
    public const string GroupedKey = "substanz";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Nach Ware"),
        new("neu", "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("laenge", "Die längsten zuerst"),
    ];

    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    public static IReadOnlyList<ListSort> Sorts(string key) => Known(key) switch
    {
        "name" => [new ListSort("bezeichnung", false)],
        "laenge" => [new ListSort("stationen", true)],
        "neu" => [],
        _ => [new ListSort(GroupedKey, false)],
    };

    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}
