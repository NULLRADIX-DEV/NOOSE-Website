using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>The filters of the drug route list.</summary>
public sealed record DrugRouteListFilter(ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null,
    string? Category = null)
{
    public DrugRouteListQuery Query(ListRequest request) => new(request, Archive, Secrecy, Category);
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

    /// <summary>All routes, one entry per category, those without one and the archive.</summary>
    public static IReadOnlyList<FilterPreset<DrugRouteListFilter>> For(bool partner, DrugRouteCategoryList categories)
    {
        var plain = For(partner);
        var own = categories.Categories
            .Select(c => new FilterPreset<DrugRouteListFilter>(CategoryKey(c.Id), c.Name, new(Category: c.Id)))
            .ToList();
        if (own.Count > 0 && categories.Without > 0)
        {
            own.Add(new(CategoryKey(DrugRouteCategoryRules.NoneKey), DrugRouteCategoryRules.NoCategory,
                new(Category: DrugRouteCategoryRules.NoneKey)));
        }
        return [plain[0], .. own, .. plain.Skip(1)];
    }

    /// <summary>The numbers behind the categories, by the keys of their entries.</summary>
    public static IEnumerable<KeyValuePair<string, int>> Counts(DrugRouteCategoryList categories)
        => categories.Categories.Select(c => KeyValuePair.Create(CategoryKey(c.Id), c.Routes))
            .Append(KeyValuePair.Create(CategoryKey(DrugRouteCategoryRules.NoneKey), categories.Without));

    private static string CategoryKey(string id) => $"kategorie-{id}";
}

/// <summary>The orders under "Ordnen"; by category and by ware the rows stand under a heading each.</summary>
public static class DrugRouteListOrders
{
    public const string Default = "kategorie";

    /// <summary>First sort key of the rows that stand under their category.</summary>
    public const string CategoryKey = "kategorie";

    /// <summary>First sort key of the rows that stand under their ware.</summary>
    public const string GroupedKey = "substanz";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Nach Kategorie"),
        new("ware", "Nach Ware"),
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
        "ware" => [new ListSort(GroupedKey, false)],
        // the name parts two categories with one place
        _ => [new ListSort(CategoryKey, false), new ListSort("kategoriename", false), new ListSort(GroupedKey, false),
            new ListSort("bezeichnung", false)],
    };

    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}
