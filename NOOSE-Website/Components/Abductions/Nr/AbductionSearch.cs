using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Abductions.Nr;

/// <summary>What may be marked as compromised: every linkable record the quick search finds, and agents.</summary>
public static class AbductionSearch
{
    public static async Task<IEnumerable<QuickHit>> FindAsync(ISearchService search, IReadOnlyList<Agent> agents, string? value,
        ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var term = value ?? string.Empty;
        // a category without a reference would be stored and read back as a deleted record
        var records = (await search.QuickSearchAsync(term, user, 10, cancellationToken))
            .Where(h => LinkService.ReferenceTypes.Contains(h.Category, StringComparer.Ordinal))
            .ToList();
        if (string.IsNullOrWhiteSpace(term))
        {
            return records;
        }
        // agents first: a compromised colleague file is the common case
        return agents
            .Where(a => (a.Codename ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase)
                        || (a.BadgeNumber ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase))
            .Take(5)
            .Select(a => new QuickHit(nameof(Agent), a.Id, a.Codename, a.BadgeNumber ?? string.Empty))
            .Concat(records);
    }
}
