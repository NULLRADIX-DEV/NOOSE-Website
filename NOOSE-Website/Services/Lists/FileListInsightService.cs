using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IFileListInsightService" />
/// <remarks>One query per kind of detail, never one per row.</remarks>
public class FileListInsightService(IDbContextFactory<AppDbContext> dbFactory,
    IPartnerVisibilityPolicyService partnerPolicy, IRecencyService recency, IMemoryCache cache) : IFileListInsightService
{
    private static readonly TimeSpan CountLifetime = TimeSpan.FromSeconds(30);

    private sealed record Head(string Id, string? First, string? Second);

    public async Task<IReadOnlyDictionary<string, FileRowExtras>> GetExtrasAsync(string entityType, IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, FileRowExtras>();
        }

        var now = DateTime.UtcNow;
        var route = entityType == nameof(DrugRoute);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Heads(db, entityType, ids, scope).ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Dictionary<string, FileRowExtras>();
        }

        var found = rows.Select(r => r.Id).ToList();
        // partners: sections their unit does not show stay out of the row as well
        var tabs = scope.PartnerAgency is { } partner
            ? await partnerPolicy.GetVisibleTabsManyAsync(partner, scope.MeId, entityType, found, cancellationToken)
            : null;
        bool Shows(string id, string tab) => tabs is null || (tabs.TryGetValue(id, out var shown) && (shown is null || shown.Contains(tab)));

        ILookup<string, NamedAgent>? leads = null;
        ILookup<string, (DateTime DueAt, bool HasTime)>? followups = null;
        ILookup<string, DateTime>? tasks = null;
        if (!scope.IsPartner)
        {
            if (!route)
            {
                leads = (await db.CaseAgents.AsNoTracking()
                        .Where(a => found.Contains(a.CaseId) && a.IsCaseLead)
                        .Select(a => new { a.CaseId, a.AgentId, a.Agent!.Codename })
                        .ToListAsync(cancellationToken))
                    .ToLookup(a => a.CaseId, a => new NamedAgent(a.AgentId, a.Codename));
                followups = (await db.Followups.AsNoTracking()
                        .Where(f => f.EntityType == entityType && found.Contains(f.EntityId) && !f.Done && f.DueAt <= now)
                        .Select(f => new { f.EntityId, f.DueAt, f.HasTime })
                        .ToListAsync(cancellationToken))
                    .ToLookup(f => f.EntityId, f => (f.DueAt, f.HasTime));
            }
            tasks = (await db.Jobs.OnlyVisible(db, scope.MayClassifiedRead, scope.MeId)
                    .Where(j => (j.Status == JobStatus.Open || j.Status == JobStatus.InProcessing)
                        && j.DueDate != null && j.DueDate < now)
                    .Join(db.Links.Where(l => l.SourceType == nameof(Job) && l.TargetType == entityType && found.Contains(l.TargetId)),
                        j => j.Id, l => l.SourceId, (j, l) => new { l.TargetId, Due = j.DueDate })
                    .ToListAsync(cancellationToken))
                .ToLookup(j => j.TargetId, j => j.Due!.Value);
        }

        Dictionary<string, List<string>>? stations = null;
        Dictionary<string, string>? photos = null;
        if (route)
        {
            var blocked = await DrugRouteService.BlockedAsync(db, scope, cancellationToken);
            stations = (await DrugRouteService.VisibleStations(db, scope, blocked).AsNoTracking()
                    .Where(s => found.Contains(s.DrugRouteId))
                    .OrderBy(s => s.SortOrder).ThenBy(s => s.CreatedAt)
                    .Select(s => new { s.DrugRouteId, s.Location })
                    .ToListAsync(cancellationToken))
                .GroupBy(s => s.DrugRouteId)
                .ToDictionary(g => g.Key, g => g.Select(s => s.Location).ToList(), StringComparer.Ordinal);
            photos = (await DrugRouteService.VisiblePhotos(db, scope, blocked).AsNoTracking()
                    .Where(p => found.Contains(p.DrugRouteId) && p.IsTitleImage)
                    .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                    .Select(p => new { p.DrugRouteId, p.Id })
                    .ToListAsync(cancellationToken))
                .GroupBy(p => p.DrugRouteId)
                .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
        }

        return rows.ToDictionary(r => r.Id, r =>
        {
            var texts = Shows(r.Id, route ? "uebersicht" : "stammdaten");
            var due = followups?[r.Id].ToList() ?? [];
            var late = tasks?[r.Id].ToList() ?? [];
            var urgent = due.Count > 0 ? UrgencyRules.FollowupDue(due.Min().DueAt, now, due.Min().HasTime)
                : late.Count > 0 ? UrgencyRules.TaskDue(late.Min(), now)
                : null;
            var lead = leads is null ? [] : leads[r.Id].OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).Take(3).ToList();
            return new FileRowExtras(
                texts ? ListWording.Summary(r.First) ?? ListWording.Summary(r.Second) : null,
                leads is null ? null : string.Join(", ", lead.Select(a => a.Name)),
                urgent,
                photos?.GetValueOrDefault(r.Id),
                stations is not null && Shows(r.Id, "stationen") ? stations.GetValueOrDefault(r.Id) ?? [] : [])
            {
                Leads = lead,
            };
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
        var cutoffs = entityType == nameof(Case)
            ? RecencyCutoffs.From(await recency.GetSettingsAsync(entityType, cancellationToken), false, now)
            : default(RecencyCutoffs);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        // the list's own query, so number and rows agree
        switch (entityType)
        {
            case nameof(Case):
                foreach (var preset in CaseListPresets.For(scope.IsPartner))
                {
                    var query = preset.Filter.Query(CaseListOrders.FirstRequest());
                    counts[preset.Key] = await CaseService.ListQuery(db, query, scope, cutoffs).CountAsync(cancellationToken);
                }
                break;
            case nameof(DrugRoute):
                foreach (var preset in DrugRouteListPresets.For(scope.IsPartner))
                {
                    var query = preset.Filter.Query(DrugRouteListOrders.FirstRequest());
                    counts[preset.Key] = await DrugRouteService.ListQuery(db, query, scope, PartnerContent.None)
                        .CountAsync(cancellationToken);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(entityType));
        }

        cache.Set(key, (IReadOnlyDictionary<string, int>)counts, CountLifetime);
        return counts;
    }

    // the two long texts of the visible records
    private static IQueryable<Head> Heads(AppDbContext db, string entityType, IReadOnlyList<string> ids, ViewerScope scope)
    {
        switch (entityType)
        {
            case nameof(Case):
                var cases = scope.PartnerAgency is { } caseAgency
                    ? db.Cases.OnlyPartnerVisible(db, caseAgency, scope.MeId)
                    : db.Cases.OnlyVisible(db, scope);
                return cases.AsNoTracking().Where(c => ids.Contains(c.Id))
                    .Select(c => new Head(c.Id, c.Summary, c.Description));
            case nameof(DrugRoute):
                var routes = scope.PartnerAgency is { } routeAgency
                    ? db.DrugRoutes.OnlyPartnerVisible(db, routeAgency, scope.MeId)
                    : db.DrugRoutes.OnlyVisible(db, scope);
                return routes.AsNoTracking().Where(r => ids.Contains(r.Id))
                    .Select(r => new Head(r.Id, r.Description, r.Findings));
            default:
                throw new ArgumentOutOfRangeException(nameof(entityType));
        }
    }
}
