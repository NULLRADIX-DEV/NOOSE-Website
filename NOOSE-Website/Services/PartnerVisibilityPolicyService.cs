using System.Collections.Frozen;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IPartnerVisibilityPolicyService" />
public class PartnerVisibilityPolicyService(IDbContextFactory<AppDbContext> dbFactory, IPartnerUnitService units,
    IMemoryCache cache, PartnerReleaseGeneration generation, TimeProvider? clock = null)
    : IPartnerVisibilityPolicyService
{
    /// <summary>Upper bound for one entry, whatever else happens.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<IReadOnlySet<string>?> GetAllowedTypesAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        if (user.GetPartnerAgency() is not { } agency)
        {
            return null;
        }
        var meId = user.GetAgentId();
        // nothing to key
        if (meId is null)
        {
            return (await ComputeAsync(user, agency, meId, _clock.GetUtcNow(), cancellationToken)).Types;
        }

        // generation before load
        var key = $"partner:allowed:{meId}:{generation.Value}:{ViewerScope.From(user)}";
        var now = _clock.GetUtcNow();
        if (cache.TryGetValue(key, out AllowedTypes? hit) && hit is not null && hit.Agency == agency && now < hit.ExpiresAt)
        {
            return hit.Types;
        }
        var computed = await ComputeAsync(user, agency, meId, now, cancellationToken);
        var lifetime = computed.ExpiresAt - now;
        if (lifetime > TimeSpan.Zero)
        {
            cache.Set(key, computed, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime });
        }
        return computed.Types;
    }

    /// <summary>One computed set; it runs out at the first end date among the shares it rests on, or after <see cref="Lifetime"/>.</summary>
    private sealed record AllowedTypes(PartnerAgency Agency, IReadOnlySet<string> Types, DateTimeOffset ExpiresAt);

    private async Task<AllowedTypes> ComputeAsync(ClaimsPrincipal user, PartnerAgency agency, string? meId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var at = now.UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // released types
        var shared = await PartnerVisibility.ActiveShares(db, at)
            .Where(s => s.Agency == agency && (s.PartnerAgentId == null || s.PartnerAgentId == meId))
            .Select(s => new { s.EntityType, Individual = s.PartnerAgentId != null, s.ValidUntil })
            .Distinct()
            .ToListAsync(cancellationToken);
        var unitShared = await PartnerVisibility.ActiveUnitShares(db, meId, at)
            .Select(s => new { s.EntityType, s.ValidUntil })
            .Distinct()
            .ToListAsync(cancellationToken);
        var expiresAt = shared.Select(s => s.ValidUntil).Concat(unitShared.Select(s => s.ValidUntil))
            .OfType<DateTime>()
            .Select(end => new DateTimeOffset(DateTime.SpecifyKind(end, DateTimeKind.Utc)))
            .Append(now + Lifetime)
            .Min();
        var ruled = await db.PartnerReleaseRules
            .Where(r => r.Agency == agency)
            .Select(r => r.EntityType)
            .ToListAsync(cancellationToken);
        var unitRuled = await db.PartnerUnitReleaseRules
            .Where(r => db.Users.Any(u => u.Id == meId && u.PartnerUnitId == r.PartnerUnitId))
            .Select(r => r.EntityType)
            .ToListAsync(cancellationToken);
        var released = new HashSet<string>(shared.Select(s => s.EntityType).Concat(unitShared.Select(s => s.EntityType))
            .Concat(ruled).Concat(unitRuled))
        {
            nameof(Document),
        };
        // a unit lead of a cross-agency taskforce reaches it without any release
        var leads = await PartnerVisibility.LeadTaskforceIds(db, agency, meId).AnyAsync(cancellationToken);
        if (leads)
        {
            released.Add(nameof(Taskforce));
        }

        // the unit from the account row, not the claim: a moved account must not keep its old unit's allowlist
        var unitRow = await UnitOf(db, meId).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var unit = unitRow is null ? null : PartnerUnitService.ToView(unitRow);
        var entry = unit?.Visibility;
        // investigations: in the menu for whoever takes part in one or may open one
        var investigations = await db.Investigations.OnlyVisible(db, ViewerScope.From(user)).AnyAsync(cancellationToken)
            || (unit?.MayCreateInvestigations == true && await db.TaskforcePartnerAgencies.AnyAsync(tp => tp.Agency == agency
                && db.Taskforces.Any(t => t.Id == tp.TaskforceId && t.Scope == TaskforceScope.CrossAgency && !t.IsArchived), cancellationToken));
        // unconfigured: all released
        if (entry is null)
        {
            var all = PartnerTabCatalog.All.Select(t => t.TypeKey).Where(released.Contains).ToHashSet();
            if (investigations)
            {
                all.Add(Navigation.NavCatalog.InvestigationTypeKey);
            }
            if (agency == PartnerAgency.Parlament)
            {
                all.Add(Navigation.NavCatalog.ParliamentTypeKey);
            }
            return new AllowedTypes(agency, all.ToFrozenSet(), expiresAt);
        }

        var allowed = new HashSet<string>(entry.Types);
        // individual account releases widen beyond the unit default
        foreach (var type in shared.Where(s => s.Individual).Select(s => s.EntityType))
        {
            allowed.Add(type);
        }
        if (leads)
        {
            allowed.Add(nameof(Taskforce));
        }
        allowed.IntersectWith(released);
        if (investigations)
        {
            allowed.Add(Navigation.NavCatalog.InvestigationTypeKey);
        }
        // the agency itself, not a release: parliament files its own inquiries
        if (agency == PartnerAgency.Parlament)
        {
            allowed.Add(Navigation.NavCatalog.ParliamentTypeKey);
        }
        return new AllowedTypes(agency, allowed.ToFrozenSet(), expiresAt);
    }

    /// <summary>The account's unit row, read fresh.</summary>
    public static IQueryable<PartnerUnit> UnitOf(AppDbContext db, string? meId)
        => db.PartnerUnits.Where(pu => db.Users.Any(u => u.Id == meId && u.PartnerAgency != null && u.PartnerUnitId == pu.Id));

    public async Task<IReadOnlySet<string>?> GetVisibleTabsAsync(ClaimsPrincipal user, string typeKey, string recordId, CancellationToken cancellationToken = default)
    {
        if (user.GetPartnerAgency() is not { } agency)
        {
            return null;
        }
        var tabs = await UnitTabsAsync(user, agency, typeKey, recordId, cancellationToken);

        // blocks beat releases
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var blocked = await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken);
        return Without(tabs, blocked, typeKey);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlySet<string>?>> GetVisibleTabsManyAsync(PartnerAgency agency,
        string? meId, string typeKey, IReadOnlyCollection<string> recordIds, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entry = (await units.GetAsync(await UnitIdAsync(db, meId, cancellationToken), cancellationToken))?.Visibility;
        var blocked = await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken);

        // individually released records and led taskforces show in full
        var whole = new HashSet<string>();
        if (entry is not null && meId is not null)
        {
            whole.UnionWith(await PartnerVisibility.ActiveShares(db)
                .Where(s => s.EntityType == typeKey && recordIds.Contains(s.EntityId) && s.PartnerAgentId == meId && s.Agency == agency)
                .Select(s => s.EntityId)
                .ToListAsync(cancellationToken));
            if (typeKey == nameof(Taskforce))
            {
                whole.UnionWith(await PartnerVisibility.LeadTaskforceIds(db, agency, meId)
                    .Where(id => recordIds.Contains(id))
                    .ToListAsync(cancellationToken));
            }
        }

        var narrowed = Without(entry is null ? null : UnitDefault(entry, typeKey), blocked, typeKey);
        var full = Without(null, blocked, typeKey);
        return recordIds.Distinct().ToDictionary(id => id, id => whole.Contains(id) ? full : narrowed);
    }

    private static IReadOnlySet<string>? Without(IReadOnlySet<string>? tabs, PartnerContent blocked, string typeKey)
    {
        if (blocked == PartnerContent.None)
        {
            return tabs;
        }
        var visible = new HashSet<string>(tabs ?? PartnerTabCatalog.TabSlugs(typeKey));
        visible.ExceptWith(PartnerContentCatalog.BlockedTabs(blocked));
        return visible;
    }

    // listed type without a tab restriction = all tabs; unlisted type = no tabs
    private static IReadOnlySet<string>? UnitDefault(PartnerUnitVisibility entry, string typeKey)
        => entry.Tabs.TryGetValue(typeKey, out var slugs) ? new HashSet<string>(slugs)
            : entry.Types.Contains(typeKey) ? null : new HashSet<string>();

    /// <summary>The account's unit as stored now; claims may lag behind a move.</summary>
    private static Task<string?> UnitIdAsync(AppDbContext db, string? meId, CancellationToken cancellationToken)
        => meId is null ? Task.FromResult<string?>(null)
            : db.Users.Where(u => u.Id == meId && u.PartnerAgency != null).Select(u => u.PartnerUnitId).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Unit allowlist for a record; null = all tabs (unconfigured unit, individually released, or led taskforce).</summary>
    private async Task<IReadOnlySet<string>?> UnitTabsAsync(ClaimsPrincipal user, PartnerAgency agency, string typeKey, string recordId, CancellationToken cancellationToken)
    {
        string? unitId;
        await using (var unitDb = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            unitId = await UnitIdAsync(unitDb, user.GetAgentId(), cancellationToken);
        }
        if ((await units.GetAsync(unitId, cancellationToken))?.Visibility is not { } entry)
        {
            return null;
        }

        // individually released record or a taskforce led as unit lead shows in full, regardless of the unit default
        var meId = user.GetAgentId();
        if (meId is not null)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var individual = await PartnerVisibility.ActiveShares(db).AnyAsync(
                s => s.EntityType == typeKey && s.EntityId == recordId && s.PartnerAgentId == meId && s.Agency == agency,
                cancellationToken);
            if (individual
                || (typeKey == nameof(Taskforce) && await PartnerVisibility.LeadTaskforceIds(db, agency, meId).ContainsAsync(recordId, cancellationToken)))
            {
                return null;
            }
        }

        return UnitDefault(entry, typeKey);
    }
}
