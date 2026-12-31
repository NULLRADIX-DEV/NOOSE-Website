using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>The filters of the case list.</summary>
public sealed record CaseListFilter(CaseStatus? Status = null, Classification? Classification = null,
    RecencyLevel? Recency = null, ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null)
{
    public CaseListQuery Query(ListRequest request)
        => new(request, Archive, Status, Classification, Recency, Secrecy: Secrecy);
}

/// <summary>The entries under "Zeigen" of the case list.</summary>
public static class CaseListPresets
{
    public const string All = "alle";

    public static IReadOnlyList<FilterPreset<CaseListFilter>> For(bool partner)
        => FilterPresets.Offered<CaseListFilter>(
        [
            new(All, "Alle Vorgänge", new()),
            new("offen", "Offene", new(Status: CaseStatus.Open)),
            new("arbeit", "In Bearbeitung", new(Status: CaseStatus.InProcessing)),
            new("fertig", "Abgeschlossene", new(Status: CaseStatus.Completed)),
            new("veraltet", "Veraltete", new(Recency: RecencyLevel.Stale)),
            new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
        ], partner);
}

/// <summary>The orders under "Ordnen"; the newest change stands first, as before.</summary>
public static class CaseListOrders
{
    public const string Default = "neu";

    public static IReadOnlyList<ListPreset> All { get; } =
    [
        new(Default, "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("stand", "Am längsten nicht gepflegt"),
        new("status", "Nach Status"),
    ];

    public static string Known(string? key) => All.Any(o => o.Key == key) ? key! : Default;

    public static IReadOnlyList<ListSort> Sorts(string key) => Known(key) switch
    {
        "name" => [new ListSort("titel", false)],
        "stand" => [new ListSort("zuletzt", false)],
        "status" => [new ListSort("status", false)],
        _ => [],
    };

    public static ListRequest FirstRequest() => new(0, RowPaging.PageSize, Sorts(Default), string.Empty);
}

/// <summary>The detailed filter as chip keys; empty means "Alle".</summary>
public sealed class CaseFilterDraft
{
    public string Status { get; set; } = string.Empty;
    public string Classification { get; set; } = string.Empty;
    public string Recency { get; set; } = string.Empty;
    public string Secrecy { get; set; } = string.Empty;
    public string Archive { get; set; } = nameof(ArchiveFilter.Active);

    public static CaseFilterDraft From(CaseListFilter filter) => new()
    {
        Status = filter.Status?.ToString() ?? string.Empty,
        Classification = filter.Classification?.ToString() ?? string.Empty,
        Recency = filter.Recency?.ToString() ?? string.Empty,
        Secrecy = filter.Secrecy?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    public CaseListFilter ToFilter()
        => new(Parse<CaseStatus>(Status), Parse<Classification>(Classification), Parse<RecencyLevel>(Recency),
            Parse<ArchiveFilter>(Archive) ?? ArchiveFilter.Active, Parse<DocumentClassification>(Secrecy));

    private static T? Parse<T>(string key) where T : struct, Enum
        => Enum.TryParse<T>(key, out var value) ? value : null;
}
