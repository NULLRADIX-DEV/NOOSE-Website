using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IFactionListInsightService" />
/// <remarks>One query per kind of detail, never one per row.</remarks>
public class FactionListInsightService(IDbContextFactory<AppDbContext> dbFactory,
    IPartnerVisibilityPolicyService partnerPolicy, IRecencyService recency, IThreatTrendService trends,
    IMemoryCache cache) : IFactionListInsightService
{
    private static readonly TimeSpan CountLifetime = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyDictionary<string, OrgRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, OrgRowExtras>();
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var visible = scope.PartnerAgency is { } agency
            ? db.Factions.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.Factions.OnlyVisible(db, scope);
        var rows = await visible.AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .Select(f => new
            {
                f.Id,
                f.Description,
                f.Targets,
                f.IsStateFaction,
                PhotoId = f.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                    .Select(p => p.Id).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Dictionary<string, OrgRowExtras>();
        }

        var found = rows.Select(r => r.Id).ToList();
        // partners: sections of the record their unit does not show stay out of the row as well
        var tabs = scope.PartnerAgency is { } partner
            ? await partnerPolicy.GetVisibleTabsManyAsync(partner, scope.MeId, nameof(Faction), found, cancellationToken)
            : null;
        bool Shows(string id, string tab) => tabs is null || (tabs.TryGetValue(id, out var shown) && (shown is null || shown.Contains(tab)));

        var people = scope.PartnerAgency is { } own
            ? db.People.OnlyPartnerVisible(db, own, scope.MeId)
            : db.People.OnlyVisible(db, scope);
        var leads = (await db.FactionMembers.AsNoTracking()
                .Where(m => found.Contains(m.FactionId) && m.IsLead)
                .Join(people, m => m.PersonId, p => p.Id, (m, p) => new { m.FactionId, p.Name })
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.FactionId, m => m.Name);

        var followups = scope.IsPartner
            ? null
            : (await db.Followups.AsNoTracking()
                    .Where(f => f.EntityType == nameof(Faction) && found.Contains(f.EntityId) && !f.Done && f.DueAt <= now)
                    .Select(f => new { f.EntityId, f.DueAt })
                    .ToListAsync(cancellationToken))
                .ToLookup(f => f.EntityId, f => f.DueAt);

        var rated = rows.Where(r => !r.IsStateFaction && Shows(r.Id, "gefaehrdung")).Select(r => r.Id).ToList();
        var scores = await trends.GetSparklinesAsync(nameof(Faction), rated, cancellationToken: cancellationToken);

        return rows.ToDictionary(r => r.Id, r =>
        {
            var master = Shows(r.Id, "stammdaten");
            var summary = master ? ListWording.Summary(r.Description) ?? ListWording.Summary(r.Targets) : null;
            var lead = Shows(r.Id, "mitglieder")
                ? string.Join(", ", leads[r.Id].Order(StringComparer.OrdinalIgnoreCase).Take(3))
                : null;
            var due = followups?[r.Id].ToList() ?? [];
            return new OrgRowExtras(
                summary,
                lead,
                Before(scores.GetValueOrDefault(r.Id)),
                due.Count > 0 ? UrgencyRules.FollowupDue(due.Min(), now) : null,
                Shows(r.Id, "fotos") ? r.PhotoId : null,
                r.IsStateFaction);
        });
    }

    public async Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var key = $"liste:fraktionen:{scope.PartnerAgency}|{scope.MeId}|{scope.RecordKey}";
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, int>? hit) && hit is not null)
        {
            return hit;
        }

        var now = DateTime.UtcNow;
        var cutoffs = RecencyCutoffs.From(await recency.GetSettingsAsync(nameof(Faction), cancellationToken), false, now);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var preset in FactionListPresets.For(scope.IsPartner))
        {
            // the list's own query, so number and rows agree
            var query = preset.Filter.Query(FactionListOrders.FirstRequest());
            counts[preset.Key] = await FactionService.ListQuery(db, query, scope, cutoffs).CountAsync(cancellationToken);
        }

        cache.Set(key, (IReadOnlyDictionary<string, int>)counts, CountLifetime);
        return counts;
    }

    // the last score that differs from today's
    private static int? Before(IReadOnlyList<int>? scores)
    {
        if (scores is not { Count: > 1 })
        {
            return null;
        }
        for (var i = scores.Count - 2; i >= 0; i--)
        {
            if (scores[i] != scores[^1])
            {
                return scores[i];
            }
        }
        return null;
    }
}
