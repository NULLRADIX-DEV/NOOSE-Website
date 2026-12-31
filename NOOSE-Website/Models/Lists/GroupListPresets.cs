using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Every filter of the person group list besides search and order.</summary>
public sealed record GroupListFilter(GroupsKind? Kind = null, ArchiveFilter Archive = ArchiveFilter.Active,
    DocumentClassification? Secrecy = null)
{
    /// <summary>The query of list and export; a search under "Alle" reaches into the archive.</summary>
    public GroupListQuery Query(ListRequest request)
    {
        var archive = this == new GroupListFilter() && !string.IsNullOrWhiteSpace(request.Search)
            ? ArchiveFilter.Including
            : Archive;
        return new(request, archive, Kind, Secrecy);
    }
}

/// <summary>The presets of the person group list; counts and clicks read the same filters.</summary>
public static class GroupListPresets
{
    public const string All = "alle";

    /// <summary>The presets a viewer is offered; renamed categories apply at once.</summary>
    public static IReadOnlyList<FilterPreset<GroupListFilter>> For(bool partner)
        => FilterPresets.Offered<GroupListFilter>(
        [
            new(All, "Alle Personengruppen", new()),
            .. GroupsKindDisplay.All.Select(k =>
                new FilterPreset<GroupListFilter>(k.ToString(), $"Nur {GroupsKindDisplay.Name(k)}", new(Kind: k))),
            new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
        ], partner);

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf(GroupListFilter filter, bool partner) => FilterPresets.KeyOf(For(partner), filter);
}
