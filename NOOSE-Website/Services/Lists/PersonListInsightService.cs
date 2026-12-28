using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IPersonListInsightService" />
/// <remarks>One query per kind of detail, never one per row.</remarks>
public class PersonListInsightService(IDbContextFactory<AppDbContext> dbFactory, IPersonService people,
    IPartnerVisibilityPolicyService partnerPolicy, IRecencyService recency, IMemoryCache cache) : IPersonListInsightService
{
    private static readonly TimeSpan CountLifetime = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyDictionary<string, PersonRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, PersonRowExtras>();
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var visible = scope.PartnerAgency is { } agency
            ? db.People.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.People.OnlyVisible(db, scope);
        var rows = await visible.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new
            {
                p.Id,
                p.Description,
                p.Look,
                p.IsWanted,
                Reference = p.ModifiedAt ?? p.CreatedAt,
                p.KeeperId,
                Keeper = db.Users.Where(u => u.Id == p.KeeperId).Select(u => u.Codename).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Dictionary<string, PersonRowExtras>();
        }

        var found = rows.Select(r => r.Id).ToList();
        // partners: sections of the record their unit does not show stay out of the row as well
        var tabs = scope.PartnerAgency is { } partner
            ? await partnerPolicy.GetVisibleTabsManyAsync(partner, scope.MeId, nameof(Person), found, cancellationToken)
            : null;
        bool Shows(string id, string tab) => tabs is null || (tabs.TryGetValue(id, out var shown) && (shown is null || shown.Contains(tab)));

        var affiliations = await people.GetAffiliationsManyAsync(found, scope, cancellationToken);
        var sightings = await SightingsAsync(db, found, scope, now, cancellationToken);
        var urgent = scope.IsPartner
            ? new Dictionary<string, string>()
            : await UrgentAsync(db, found, scope, now, cancellationToken);

        return rows.ToDictionary(r => r.Id, r =>
        {
            var group = Shows(r.Id, "zugehoerigkeit") && affiliations.TryGetValue(r.Id, out var own) && own.Count > 0
                ? own[0].IsSuspected ? $"{own[0].Name} (Verdacht)" : own[0].Name
                : null;
            var seen = Shows(r.Id, "ueberwachung") && sightings.TryGetValue(r.Id, out var last)
                ? ListWording.Seen(last.Start, last.Location, now)
                : ListWording.Changed(r.Reference, now);
            var profile = Shows(r.Id, "steckbrief");
            return new PersonRowExtras(
                profile ? ListWording.Summary(r.Description) : null,
                seen,
                group,
                scope.IsPartner || string.IsNullOrWhiteSpace(r.Keeper) ? null : r.Keeper,
                r.IsWanted && Shows(r.Id, "einstufung"),
                urgent.GetValueOrDefault(r.Id),
                profile ? PersonLook.Parse(r.Look) : null)
            {
                KeeperId = scope.IsPartner || string.IsNullOrWhiteSpace(r.Keeper) ? null : r.KeeperId,
            };
        });
    }

    public async Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var key = $"liste:personen:{scope.PartnerAgency}|{scope.MeId}|{scope.RecordKey}";
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, int>? hit) && hit is not null)
        {
            return hit;
        }

        var now = DateTime.UtcNow;
        var cutoffs = RecencyCutoffs.From(await recency.GetSettingsAsync(nameof(Person), cancellationToken), false, now);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var preset in PersonListPresets.For(scope.IsPartner))
        {
            // the list's own query, so number and rows agree
            var query = preset.Filter.Query(PersonListOrders.FirstRequest(), scope.MeId);
            counts[preset.Key] = await PersonService.ListQuery(db, query, scope, cutoffs, now).CountAsync(cancellationToken);
        }

        cache.Set(key, (IReadOnlyDictionary<string, int>)counts, CountLifetime);
        return counts;
    }

    private sealed record Sighting(string Id, string PersonId, DateTime Start, string? Location);

    /// <summary>The newest sighting the viewer may open, per person.</summary>
    private static async Task<Dictionary<string, Sighting>> SightingsAsync(AppDbContext db, List<string> ids,
        ViewerScope scope, DateTime now, CancellationToken cancellationToken)
    {
        var entries = await db.Observations.AsNoTracking()
            .Where(o => ids.Contains(o.PersonId) && o.Start <= now)
            .Select(o => new Sighting(o.Id, o.PersonId, o.Start, o.Location))
            .ToListAsync(cancellationToken);
        if (scope.PartnerAgency is { } agency)
        {
            var released = await PartnerVisibility.VisibleChildIdsAsync(db, nameof(Observation),
                entries.Select(o => (nameof(Person), o.PersonId, o.Id)).ToList(), agency, scope.MeId, cancellationToken);
            entries = entries.Where(o => released.Contains(o.Id)).ToList();
        }

        return entries.GroupBy(o => o.PersonId).ToDictionary(g => g.Key, g => g.MaxBy(o => o.Start)!);
    }

    /// <summary>The first urgent point per person; internal viewers only.</summary>
    private static async Task<Dictionary<string, string>> UrgentAsync(AppDbContext db, List<string> ids,
        ViewerScope scope, DateTime now, CancellationToken cancellationToken)
    {
        var soon = now + UrgencyRules.WarrantSoon;
        // orders of an investigation have a finer gate, so they stay out
        var orders = await db.Warrants.AsNoTracking().OnlyVisible(db, scope)
            .Where(w => ids.Contains(w.PersonId) && w.InvestigationId == null && w.Status == WarrantStatus.Signed
                && w.ValidUntil != null && w.ValidUntil > now && w.ValidUntil <= soon)
            .Select(w => new { w.PersonId, Until = w.ValidUntil!.Value })
            .ToListAsync(cancellationToken);
        var followups = await db.Followups.AsNoTracking()
            .Where(f => f.EntityType == nameof(Person) && ids.Contains(f.EntityId) && !f.Done && f.DueAt <= now)
            .Select(f => new { f.EntityId, f.DueAt, f.HasTime })
            .ToListAsync(cancellationToken);

        var urgent = followups.GroupBy(f => f.EntityId)
            .Select(g => g.OrderBy(f => f.DueAt).First())
            .ToDictionary(f => f.EntityId, f => UrgencyRules.FollowupDue(f.DueAt, now, f.HasTime));
        foreach (var order in orders.GroupBy(o => o.PersonId))
        {
            urgent[order.Key] = UrgencyRules.WarrantRunsOut(order.Min(o => o.Until), now);
        }
        return urgent;
    }
}
