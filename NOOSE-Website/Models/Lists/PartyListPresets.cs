using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Every filter of the party list besides search and order.</summary>
public sealed record PartyListFilter(ArchiveFilter Archive = ArchiveFilter.Active, DocumentClassification? Secrecy = null)
{
    /// <summary>The query of list and export; a search under "Alle" reaches into the archive.</summary>
    public PartyListQuery Query(ListRequest request)
    {
        var archive = this == new PartyListFilter() && !string.IsNullOrWhiteSpace(request.Search)
            ? ArchiveFilter.Including
            : Archive;
        return new(request, archive, Secrecy);
    }
}

/// <summary>The presets of the party list; counts and clicks read the same filters.</summary>
public static class PartyListPresets
{
    public const string All = "alle";

    private static readonly IReadOnlyList<FilterPreset<PartyListFilter>> Everything =
    [
        new(All, "Alle Parteien", new()),
        new("archiv", "Das Archiv", new(Archive: ArchiveFilter.Only)),
    ];

    /// <summary>The presets a viewer is offered.</summary>
    public static IReadOnlyList<FilterPreset<PartyListFilter>> For(bool partner) => FilterPresets.Offered(Everything, partner);

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf(PartyListFilter filter, bool partner) => FilterPresets.KeyOf(For(partner), filter);
}
