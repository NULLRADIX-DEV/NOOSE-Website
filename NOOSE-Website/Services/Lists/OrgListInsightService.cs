using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IOrgListInsightService" />
/// <remarks>One query per kind of detail, never one per row.</remarks>
public class OrgListInsightService(IDbContextFactory<AppDbContext> dbFactory,
    IPartnerVisibilityPolicyService partnerPolicy, IRecencyService recency, IThreatTrendService trends,
    IMemoryCache cache) : IOrgListInsightService
{
    private static readonly TimeSpan CountLifetime = TimeSpan.FromSeconds(30);

    private sealed record Head(string Id, string? Description, string? Targets, bool State, string? PhotoId);

    private sealed record Leader(string RecordId, string Name);

    public async Task<IReadOnlyDictionary<string, OrgRowExtras>> GetExtrasAsync(string entityType, IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, OrgRowExtras>();
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Heads(db, entityType, ids, scope).ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Dictionary<string, OrgRowExtras>();
        }

        var found = rows.Select(r => r.Id).ToList();
        // partners: sections of the record their unit does not show stay out of the row as well
        var tabs = scope.PartnerAgency is { } partner
            ? await partnerPolicy.GetVisibleTabsManyAsync(partner, scope.MeId, entityType, found, cancellationToken)
            : null;
        bool Shows(string id, string tab) => tabs is null || (tabs.TryGetValue(id, out var shown) && (shown is null || shown.Contains(tab)));

        var leads = (await Leads(db, entityType, found, scope).ToListAsync(cancellationToken))
            .ToLookup(m => m.RecordId, m => m.Name);

        var followups = scope.IsPartner
            ? null
            : (await db.Followups.AsNoTracking()
                    .Where(f => f.EntityType == entityType && found.Contains(f.EntityId) && !f.Done && f.DueAt <= now)
                    .Select(f => new { f.EntityId, f.DueAt, f.HasTime })
                    .ToListAsync(cancellationToken))
                .ToLookup(f => f.EntityId, f => (f.DueAt, f.HasTime));

        // only factions are rated
        var scores = entityType == nameof(Faction)
            ? await trends.GetSparklinesAsync(entityType,
                rows.Where(r => !r.State && Shows(r.Id, "gefaehrdung")).Select(r => r.Id).ToList(),
                cancellationToken: cancellationToken)
            : null;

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
                Before(scores?.GetValueOrDefault(r.Id)),
                due.Count > 0 ? UrgencyRules.FollowupDue(due.Min().DueAt, now, due.Min().HasTime) : null,
                Shows(r.Id, "fotos") ? r.PhotoId : null,
                r.State);
        });
    }

    public async Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(string entityType, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var key = $"liste:{entityType}:{scope.PartnerAgency}|{scope.MeId}|{scope.RecordKey}";
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, int>? hit) && hit is not null)
        {
            return hit;
        }

        var now = DateTime.UtcNow;
        var cutoffs = RecencyCutoffs.From(await recency.GetSettingsAsync(entityType, cancellationToken), false, now);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        // the list's own query, so number and rows agree
        switch (entityType)
        {
            case nameof(Faction):
                foreach (var preset in FactionListPresets.For(scope.IsPartner))
                {
                    var query = preset.Filter.Query(FactionListOrders.FirstRequest());
                    counts[preset.Key] = await FactionService.ListQuery(db, query, scope, cutoffs).CountAsync(cancellationToken);
                }
                break;
            case nameof(PersonGroup):
                foreach (var preset in GroupListPresets.For(scope.IsPartner))
                {
                    var query = preset.Filter.Query(OrgListOrders.FirstRequest());
                    counts[preset.Key] = await PersonGroupService.ListQuery(db, query, scope, cutoffs).CountAsync(cancellationToken);
                }
                break;
            case nameof(Party):
                foreach (var preset in PartyListPresets.For(scope.IsPartner))
                {
                    var query = preset.Filter.Query(OrgListOrders.FirstRequest());
                    counts[preset.Key] = await PartyService.ListQuery(db, query, scope, cutoffs).CountAsync(cancellationToken);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(entityType));
        }

        cache.Set(key, (IReadOnlyDictionary<string, int>)counts, CountLifetime);
        return counts;
    }

    // description, targets and title image of the visible records
    private static IQueryable<Head> Heads(AppDbContext db, string entityType, IReadOnlyList<string> ids, ViewerScope scope)
    {
        switch (entityType)
        {
            case nameof(Faction):
                var factions = scope.PartnerAgency is { } factionAgency
                    ? db.Factions.OnlyPartnerVisible(db, factionAgency, scope.MeId)
                    : db.Factions.OnlyVisible(db, scope);
                return factions.AsNoTracking().Where(f => ids.Contains(f.Id))
                    .Select(f => new Head(f.Id, f.Description, f.Targets, f.IsStateFaction,
                        f.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                            .Select(p => p.Id).FirstOrDefault()));
            case nameof(PersonGroup):
                var groups = scope.PartnerAgency is { } groupAgency
                    ? db.PersonGroups.OnlyPartnerVisible(db, groupAgency, scope.MeId)
                    : db.PersonGroups.OnlyVisible(db, scope);
                return groups.AsNoTracking().Where(g => ids.Contains(g.Id))
                    .Select(g => new Head(g.Id, g.Description, g.Targets, false,
                        g.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                            .Select(p => p.Id).FirstOrDefault()));
            case nameof(Party):
                var parties = scope.PartnerAgency is { } partyAgency
                    ? db.Parties.OnlyPartnerVisible(db, partyAgency, scope.MeId)
                    : db.Parties.OnlyVisible(db, scope);
                return parties.AsNoTracking().Where(p => ids.Contains(p.Id))
                    .Select(pt => new Head(pt.Id, pt.Description, pt.Targets, false,
                        pt.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                            .Select(p => p.Id).FirstOrDefault()));
            default:
                throw new ArgumentOutOfRangeException(nameof(entityType));
        }
    }

    // leading members the viewer may see
    private static IQueryable<Leader> Leads(AppDbContext db, string entityType, List<string> ids, ViewerScope scope)
    {
        var people = scope.PartnerAgency is { } agency
            ? db.People.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.People.OnlyVisible(db, scope);
        return entityType switch
        {
            nameof(Faction) => db.FactionMembers.AsNoTracking()
                .Where(m => ids.Contains(m.FactionId) && m.IsLead)
                .Join(people, m => m.PersonId, p => p.Id, (m, p) => new Leader(m.FactionId, p.Name)),
            nameof(PersonGroup) => db.PersonGroupMembers.AsNoTracking()
                .Where(m => ids.Contains(m.PersonGroupId) && m.IsLead)
                .Join(people, m => m.PersonId, p => p.Id, (m, p) => new Leader(m.PersonGroupId, p.Name)),
            nameof(Party) => db.PartyMembers.AsNoTracking()
                .Where(m => ids.Contains(m.PartyId) && m.IsLead)
                .Join(people, m => m.PersonId, p => p.Id, (m, p) => new Leader(m.PartyId, p.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(entityType)),
        };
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
