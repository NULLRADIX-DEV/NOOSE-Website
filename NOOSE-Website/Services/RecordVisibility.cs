using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Read gate of the nine record types that carry a clearance level; SQL twin of ClearanceScope.CanSee.</summary>
public static class RecordVisibility
{
    /// <summary>Records the viewer may see. Partners go through their own release gate at the call site.</summary>
    public static IQueryable<T> OnlyVisible<T>(this IQueryable<T> query, AppDbContext db, ClearanceScope scope)
        where T : class, IClassifiableRecord
    {
        // locals keep parameters
        var seesAll = scope.SeesAll;
        var fap = scope.IsInternal;
        var rap = scope.IsInternal && scope.HasRap;
        var aap = scope.IsInternal && scope.HasAap;
        var deptLevel = scope.IsInternal ? LevelOf(scope.Department) : null;
        var hasDept = deptLevel is not null;
        var dept = deptLevel ?? DocumentClassification.None;
        var meId = scope.IsInternal ? scope.MeId : null;
        var sap = meId is not null;
        var typeName = typeof(T).Name;
        return query.Where(x => seesAll
            || x.SecrecyLevel == DocumentClassification.None
            || (fap && x.SecrecyLevel == DocumentClassification.Fap)
            || (rap && x.SecrecyLevel == DocumentClassification.Tru)
            || (aap && x.SecrecyLevel == DocumentClassification.Hrb)
            || (hasDept && x.SecrecyLevel == dept)
            || (sap && x.SecrecyLevel == DocumentClassification.Sap
                && db.SapGrants.Any(g => g.EntityType == typeName && g.EntityId == x.Id && g.AgentId == meId)));
    }

    /// <summary>Records the viewer may see, by the clearance a full viewer scope carries.</summary>
    public static IQueryable<T> OnlyVisible<T>(this IQueryable<T> query, AppDbContext db, ViewerScope scope)
        where T : class, IClassifiableRecord
        => query.OnlyVisible(db, scope.Clearance);

    /// <summary>Records without any clearance level: the audience of partners and the public area.</summary>
    public static IQueryable<T> OnlyUnrestricted<T>(this IQueryable<T> query)
        where T : class, IClassifiableRecord
        => query.Where(x => x.SecrecyLevel == DocumentClassification.None);

    /// <summary>Records a Discord channel may show: Open and FAP only.</summary>
    public static IQueryable<T> OnlyChannelSafe<T>(this IQueryable<T> query)
        where T : class, IClassifiableRecord
        => query.Where(x => x.SecrecyLevel == DocumentClassification.None || x.SecrecyLevel == DocumentClassification.Fap);

    /// <summary>Point-check by type name. Missing, invisible and unknown type are the same answer.</summary>
    /// <remarks>A document is checked with its taskforce and exclusion layers as for a viewer without leadership.</remarks>
    public static Task<bool> IsVisibleAsync(AppDbContext db, string entityType, string entityId, ClearanceScope scope,
        CancellationToken cancellationToken = default)
        => entityType switch
        {
            nameof(Person) => AnyVisibleAsync(db.People, db, entityId, scope, cancellationToken),
            nameof(Faction) => AnyVisibleAsync(db.Factions, db, entityId, scope, cancellationToken),
            nameof(PersonGroup) => AnyVisibleAsync(db.PersonGroups, db, entityId, scope, cancellationToken),
            nameof(Party) => AnyVisibleAsync(db.Parties, db, entityId, scope, cancellationToken),
            nameof(DrugRoute) => AnyVisibleAsync(db.DrugRoutes, db, entityId, scope, cancellationToken),
            nameof(Operation) => AnyVisibleAsync(db.Operations, db, entityId, scope, cancellationToken),
            nameof(Case) => AnyVisibleAsync(db.Cases, db, entityId, scope, cancellationToken),
            nameof(LibraryFile) => AnyVisibleAsync(db.LibraryFiles, db, entityId, scope, cancellationToken),
            nameof(Document) => DocumentVisibility.IsVisibleAsync(db, entityId,
                new DocumentViewerScope(scope, IsLeadership: false, IsAdmin: false, scope.MeId), cancellationToken),
            _ => Task.FromResult(false),
        };

    /// <summary>Of a candidate id set, those the viewer may see. Absent = hidden.</summary>
    public static async Task<HashSet<string>> VisibleIdsAsync<T>(AppDbContext db, IReadOnlyCollection<string> ids,
        ClearanceScope scope, CancellationToken cancellationToken = default)
        where T : class, IClassifiableRecord
    {
        if (ids.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
        var visible = await db.Set<T>().OnlyVisible(db, scope)
            .Where(x => ids.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        return visible.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Of a candidate id set, the records whose SAP list names the viewer; one query per batch.</summary>
    public static async Task<HashSet<string>> SapMembershipAsync(AppDbContext db, string entityType,
        IReadOnlyCollection<string> ids, string? meId, CancellationToken cancellationToken = default)
    {
        if (meId is null || ids.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
        var listed = await db.SapGrants.AsNoTracking()
            .Where(g => g.EntityType == entityType && g.AgentId == meId && ids.Contains(g.EntityId))
            .Select(g => g.EntityId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return listed.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Of rows already loaded with their level, the ids the viewer may see; at most one SAP query.</summary>
    public static async Task<HashSet<string>> VisibleLoadedIdsAsync(AppDbContext db, string entityType,
        IEnumerable<(string Id, DocumentClassification Level)> rows, ClearanceScope scope,
        CancellationToken cancellationToken = default)
    {
        var loaded = rows.ToList();
        // list only matters there
        List<string> sapIds = scope.SeesAll || !scope.IsInternal
            ? []
            : loaded.Where(r => r.Level == DocumentClassification.Sap).Select(r => r.Id).Distinct().ToList();
        var listed = await SapMembershipAsync(db, entityType, sapIds, scope.MeId, cancellationToken);
        return loaded.Where(r => scope.CanSee(r.Level, listed.Contains(r.Id)))
            .Select(r => r.Id)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>In-memory check of one loaded row; asks the SAP list only for a SAP record.</summary>
    public static async Task<bool> CanSeeLoadedAsync(AppDbContext db, string entityType, string entityId,
        DocumentClassification level, ClearanceScope scope, CancellationToken cancellationToken = default)
        => (await VisibleLoadedIdsAsync(db, entityType, [(entityId, level)], scope, cancellationToken)).Contains(entityId);

    /// <summary>Agents who may read a record at this level: the same rule as <see cref="OnlyVisible{T}(IQueryable{T}, AppDbContext, ClearanceScope)"/> in agent terms.</summary>
    /// <remarks>Only active in-house accounts; TRU is read from the stored flag the division rules write.</remarks>
    public static IQueryable<Agent> WhoMaySee(this IQueryable<Agent> agents, AppDbContext db, string entityType,
        string entityId, DocumentClassification level, DateTime utcNow)
    {
        var board = DivisionRules.BoardFloor;
        var active = agents.Where(a => a.Status == AgentStatus.Active && a.PartnerAgency == null);
        switch (level)
        {
            case DocumentClassification.None:
                return active;
            case DocumentClassification.Fap:
                return active.Where(a => a.Rank != null || a.IsAdmin || a.IsTeamLead);
            case DocumentClassification.Leadership:
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead);
            case DocumentClassification.Tru:
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead
                    || (a.Rank != null && (a.IsTRU || db.AgentClearanceGrants.Any(g => g.AgentId == a.Id
                        && g.Program == ClearanceProgram.Rap && (g.ValidUntil == null || g.ValidUntil > utcNow)))));
            case DocumentClassification.Hrb:
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead
                    || (a.Rank != null && (a.IsHRB || db.AgentClearanceGrants.Any(g => g.AgentId == a.Id
                        && g.Program == ClearanceProgram.Aap && (g.ValidUntil == null || g.ValidUntil > utcNow)))));
            case DocumentClassification.Sap:
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead
                    || (a.Rank != null && db.SapGrants.Any(g => g.EntityType == entityType
                        && g.EntityId == entityId && g.AgentId == a.Id)));
            case DocumentClassification.DepartmentDoa:
            case DocumentClassification.DepartmentGiu:
            case DocumentClassification.DepartmentCiu:
                var department = DocumentClassificationRules.DepartmentOf(level);
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead
                    || (a.Rank != null && a.Department == department));
            default:
                // fail closed
                return active.Where(a => false);
        }
    }

    private static Task<bool> AnyVisibleAsync<T>(IQueryable<T> set, AppDbContext db, string id, ClearanceScope scope,
        CancellationToken cancellationToken)
        where T : class, IClassifiableRecord
        => set.OnlyVisible(db, scope).AnyAsync(x => x.Id == id, cancellationToken);

    private static DocumentClassification? LevelOf(Department? department)
        => department is { } d && Enum.IsDefined(d) ? DocumentClassificationRules.ForDepartment(d) : null;
}
