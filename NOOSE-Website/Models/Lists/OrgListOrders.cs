using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>The orders under "Ordnen" of person groups and parties; the newest change stands first, as before.</summary>
public static class OrgListOrders
{
    public const string Default = "neu";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("stand", "Am längsten nicht gepflegt"),
        new("mitglieder", "Die größten zuerst"),
    ];

    /// <summary>A known key, else the default.</summary>
    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    /// <summary>The sort of an order key; the newest change needs none.</summary>
    public static IReadOnlyList<ListSort> Sorts(string key) => Known(key) switch
    {
        "name" => [new ListSort("name", false)],
        "stand" => [new ListSort("zuletzt", false)],
        "mitglieder" => [new ListSort("mitglieder", true)],
        _ => [],
    };

    /// <summary>The first request of a list as it opens, which the prefetch warms.</summary>
    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}
