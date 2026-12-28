using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IOperationListInsightService" />
/// <remarks>One query per kind of detail, never one per row.</remarks>
public class OperationListInsightService(IDbContextFactory<AppDbContext> dbFactory,
    IPartnerVisibilityPolicyService partnerPolicy, IRecencyService recency, IMemoryCache cache) : IOperationListInsightService
{
    private static readonly TimeSpan CountLifetime = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyDictionary<string, OperationRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, OperationRowExtras>();
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var visible = scope.PartnerAgency is { } agency
            ? db.Operations.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.Operations.OnlyVisible(db, scope);
        var rows = await visible.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .Select(o => new Row(o.Id, o.Expiry, o.Result, o.Legitimation, o.Status, o.Start, o.Location))
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Dictionary<string, OperationRowExtras>();
        }

        var found = rows.Select(r => r.Id).ToList();
        // partners: no agents, no hint, and no text or place their unit does not show
        if (scope.PartnerAgency is { } partner)
        {
            var tabs = await partnerPolicy.GetVisibleTabsManyAsync(partner, scope.MeId, nameof(Operation), found, cancellationToken);
            return rows.ToDictionary(r => r.Id, r =>
            {
                var master = tabs.TryGetValue(r.Id, out var shown) && (shown is null || shown.Contains("stammdaten"));
                return new OperationRowExtras(master ? SummaryOf(r) : null, null, 0, null, master ? r.Location : null);
            });
        }

        var agents = (await db.OperationAgents.AsNoTracking()
                .Where(a => found.Contains(a.OperationId))
                .Select(a => new { a.OperationId, a.AgentId, a.IsInvestigationLead, Codename = a.Agent != null ? a.Agent.Codename : null })
                .ToListAsync(cancellationToken))
            .ToLookup(a => a.OperationId);
        var followups = (await db.Followups.AsNoTracking()
                .Where(f => f.EntityType == nameof(Operation) && found.Contains(f.EntityId) && !f.Done && f.DueAt <= now)
                .Select(f => new { f.EntityId, f.DueAt, f.HasTime })
                .ToListAsync(cancellationToken))
            .ToLookup(f => f.EntityId, f => (f.DueAt, f.HasTime));

        return rows.ToDictionary(r => r.Id, r =>
        {
            var leads = agents[r.Id]
                .Where(a => a.IsInvestigationLead && !string.IsNullOrWhiteSpace(a.Codename))
                .Select(a => new NamedAgent(a.AgentId, a.Codename!.Trim()))
                .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var due = followups[r.Id].ToList();
            var urgent = due.Count > 0 ? UrgencyRules.FollowupDue(due.Min().DueAt, now, due.Min().HasTime)
                : r.Status != OperationStatus.Planned ? null
                : string.IsNullOrWhiteSpace(r.Legitimation) ? UrgencyRules.LegitimationMissing
                : r.Start is { } start && start > now && start <= now + UrgencyRules.OperationSoon ? UrgencyRules.StartsSoon
                : null;
            return new OperationRowExtras(SummaryOf(r), leads.Count == 0 ? null : string.Join(", ", leads.Select(a => a.Name)),
                agents[r.Id].Count(), urgent, r.Location) { Leads = leads };
        });
    }

    public async Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var key = $"liste:operationen:{scope.PartnerAgency}|{scope.MeId}|{scope.RecordKey}";
        if (cache.TryGetValue(key, out IReadOnlyDictionary<string, int>? hit) && hit is not null)
        {
            return hit;
        }

        var now = DateTime.UtcNow;
        var cutoffs = RecencyCutoffs.From(await recency.GetSettingsAsync(nameof(Operation), cancellationToken), false, now);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var preset in OperationListPresets.For(scope.IsPartner))
        {
            // the list's own query, so number and rows agree
            var query = preset.Filter.Query(OperationListOrders.FirstRequest(), scope.MeId);
            counts[preset.Key] = await OperationService.ListQuery(db, query, scope, cutoffs, []).CountAsync(cancellationToken);
        }

        cache.Set(key, (IReadOnlyDictionary<string, int>)counts, CountLifetime);
        return counts;
    }

    private sealed record Row(string Id, string? Expiry, string? Result, string? Legitimation, OperationStatus Status, DateTime? Start,
        string? Location);

    // the course of the operation, else how it ended
    private static string? SummaryOf(Row row) => ListWording.Summary(row.Expiry) ?? ListWording.Summary(row.Result);
}
