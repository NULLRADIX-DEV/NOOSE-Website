using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Organisations;

/// <summary>One section of a faction file and how old its stamp is.</summary>
public sealed record FacetState(FactionRecencyFacet Facet, DateTime RefreshedUtc, RecencyLevel Level, bool IsOldest);

/// <summary>The freshness of a faction: the oldest of its stamps decides.</summary>
public sealed record FactionFreshness(RecencyLevel Level, DateTime Reference, FactionRecencyFacet Oldest,
    IReadOnlyList<FacetState> Facets)
{
    /// <summary>State factions, exempt and archived files always read as current; partners never learn about docs.</summary>
    public static FactionFreshness For(Data.Entities.Factions.Faction faction, RecencySettings settings, bool includeDocs,
        DateTime nowUtc)
    {
        var forced = faction.IsStateFaction || faction.AgingDisabled || settings.AgingDisabled || faction.IsArchived;
        RecencyLevel At(DateTime refreshed) => forced
            ? RecencyLevel.Fresh
            : RecencyAssessment.Level(settings.WarningDays, settings.StaleDays, refreshed, nowUtc);

        var reference = FactionRecency.Reference(faction, includeDocs);
        return new FactionFreshness(At(reference), reference, FactionRecency.Oldest(faction, includeDocs),
            FactionRecency.Facets(faction, includeDocs)
                .Select(s => new FacetState(s.Facet, s.RefreshedUtc, At(s.RefreshedUtc), s.IsOldest))
                .ToList());
    }
}
