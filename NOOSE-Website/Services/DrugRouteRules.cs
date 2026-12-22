using System.Security.Claims;
using NOOSE_Website.Authorization;

namespace NOOSE_Website.Services;

/// <summary>What makes two drug routes the same route; one active record per route.</summary>
public static class DrugRouteRules
{
    /// <summary>Comparison key: case, outer and doubled whitespace do not make a different route.</summary>
    public static string Key(string? designation)
        => string.Join(' ', (designation ?? string.Empty)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();

    /// <summary>Highest head count one sighting may carry.</summary>
    public const int MaxSighted = 500;

    public const int MaxSightingNote = 1000;

    /// <summary>Label of a sighting that names no station.</summary>
    public const string WholeRoute = "Ganze Route";

    /// <summary>Author or leadership; the page and the service ask the same rule.</summary>
    public static bool MayChangeSighting(string? authorId, ClaimsPrincipal actor)
        => actor.MayWrite() && (actor.IsLeadership() || (authorId is not null && authorId == actor.GetAgentId()));

    /// <summary>Station label of a sighting; a removed station keeps its name.</summary>
    public static string StationLabel(string location, bool removed) => removed ? $"{location} (entfernt)" : location;

    /// <summary>Heading for routes without a substance.</summary>
    public const string NoSubstance = "Ohne Ware";

    /// <summary>Group heading per substance: the spelling most routes use, same rule as <see cref="Key"/>.</summary>
    public static Func<string?, string> SubstanceGroups(IEnumerable<string?> substances)
    {
        var headings = substances
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => string.Join(' ', s!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .GroupBy(Key)
            .ToDictionary(g => g.Key, g => g
                .GroupBy(s => s)
                .OrderByDescending(v => v.Count())
                .ThenBy(v => v.Key, StringComparer.Ordinal)
                .First().Key);
        return substance => headings.GetValueOrDefault(Key(substance)) ?? NoSubstance;
    }
}
