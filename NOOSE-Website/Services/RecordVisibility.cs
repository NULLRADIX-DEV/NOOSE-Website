using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Activities;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Read gate of the nine record types that carry a clearance level; SQL twin of ClearanceScope.CanSee.</summary>
public static class RecordVisibility
{
    /// <summary>Records the viewer may see. Partners go through their own release gate at the call site.</summary>
    /// <remarks>Clearance layer only; documents need the DocumentVisibility overloads for all three layers.</remarks>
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
        var sap = meId is not null && !scope.ChannelOnly;
        var typeName = typeof(T).Name;
        // undefined level: nobody
        return query.Where(x => x.SecrecyLevel == DocumentClassification.None
            || ((seesAll || fap) && x.SecrecyLevel == DocumentClassification.Fap)
            || (seesAll && x.SecrecyLevel == DocumentClassification.Leadership)
            || ((seesAll || rap) && x.SecrecyLevel == DocumentClassification.Tru)
            || ((seesAll || aap) && x.SecrecyLevel == DocumentClassification.Hrb)
            || (seesAll && (x.SecrecyLevel == DocumentClassification.DepartmentDoa
                || x.SecrecyLevel == DocumentClassification.DepartmentGiu
                || x.SecrecyLevel == DocumentClassification.DepartmentCiu))
            || (hasDept && x.SecrecyLevel == dept)
            || (x.SecrecyLevel == DocumentClassification.Sap && (seesAll
                || (sap && db.SapGrants.Any(g => g.EntityType == typeName && g.EntityId == x.Id && g.AgentId == meId)))));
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

    /// <summary>Records on a level beyond FAP; who may see them is a separate question.</summary>
    public static IQueryable<T> OnlyRestricted<T>(this IQueryable<T> query)
        where T : class, IClassifiableRecord
        => query.Where(x => x.SecrecyLevel != DocumentClassification.None && x.SecrecyLevel != DocumentClassification.Fap);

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
    /// <remarks>Documents are routed to DocumentVisibility, so they keep their taskforce and exclusion layers.</remarks>
    public static async Task<HashSet<string>> VisibleIdsAsync<T>(AppDbContext db, IReadOnlyCollection<string> ids,
        ClearanceScope scope, CancellationToken cancellationToken = default)
        where T : class, IClassifiableRecord
    {
        if (typeof(T) == typeof(Document))
        {
            return await DocumentVisibility.VisibleIdsAsync(db, ids,
                new DocumentViewerScope(scope, IsLeadership: false, IsAdmin: false, scope.MeId), cancellationToken);
        }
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

    /// <summary>One of the nine record types that carry a clearance level.</summary>
    public static bool CarriesLevel(string entityType)
        => entityType is nameof(Person) or nameof(Faction) or nameof(PersonGroup) or nameof(Party) or nameof(DrugRoute)
            or nameof(Operation) or nameof(Case) or nameof(Document) or nameof(LibraryFile);

    /// <summary>A known type without a level that carries links, tags, comments, fields or an aging exemption.</summary>
    /// <remarks>Compared exactly, so a misspelled type is neither this nor <see cref="CarriesLevel"/>.</remarks>
    public static bool IsLevelFree(string entityType)
        => entityType is nameof(Taskforce) or nameof(Agent) or nameof(Job) or nameof(Appointment) or nameof(Law)
            or nameof(Meeting) or nameof(MeetingAgendaItem) or nameof(PersonDoc) or nameof(Observation)
            or nameof(Bewerbung) or nameof(Hinweis) or nameof(Ticket) or nameof(Presentation) or nameof(Warrant)
            or nameof(RegulationParagraph) or nameof(AgentActivity) or nameof(AgentAbduction)
            or nameof(EvidenceItem) or nameof(EvidenceEntry) or nameof(KassenBuchung)
            or nameof(FinancingRequest) or nameof(FoodRequest) or nameof(AdministrationWorkspace)
            or nameof(DisciplinaryProceeding) or nameof(ParliamentaryInquiry);

    /// <summary>Stored level of a record, trashed ones included; null without a row or for a type that carries none.</summary>
    public static Task<DocumentClassification?> StoredLevelAsync(AppDbContext db, string entityType, string entityId,
        CancellationToken cancellationToken = default)
        => LevelByTypeAsync(db, entityType, entityId, trashed: true, cancellationToken);

    /// <summary>Level of a record outside the trash; null without one or for a type that carries none.</summary>
    public static Task<DocumentClassification?> LiveLevelAsync(AppDbContext db, string entityType, string entityId,
        CancellationToken cancellationToken = default)
        => LevelByTypeAsync(db, entityType, entityId, trashed: false, cancellationToken);

    private static Task<DocumentClassification?> LevelByTypeAsync(AppDbContext db, string entityType, string entityId,
        bool trashed, CancellationToken cancellationToken)
        => entityType switch
        {
            nameof(Person) => LevelAsync(db.People, entityId, trashed, cancellationToken),
            nameof(Faction) => LevelAsync(db.Factions, entityId, trashed, cancellationToken),
            nameof(PersonGroup) => LevelAsync(db.PersonGroups, entityId, trashed, cancellationToken),
            nameof(Party) => LevelAsync(db.Parties, entityId, trashed, cancellationToken),
            nameof(DrugRoute) => LevelAsync(db.DrugRoutes, entityId, trashed, cancellationToken),
            nameof(Operation) => LevelAsync(db.Operations, entityId, trashed, cancellationToken),
            nameof(Case) => LevelAsync(db.Cases, entityId, trashed, cancellationToken),
            nameof(Document) => LevelAsync(db.Documents, entityId, trashed, cancellationToken),
            nameof(LibraryFile) => LevelAsync(db.LibraryFiles, entityId, trashed, cancellationToken),
            _ => Task.FromResult<DocumentClassification?>(null),
        };

    private static Task<DocumentClassification?> LevelAsync<T>(IQueryable<T> set, string id, bool trashed,
        CancellationToken cancellationToken)
        where T : class, IClassifiableRecord
        => (trashed ? set.IgnoreQueryFilters() : set).Where(x => x.Id == id)
            .Select(x => (DocumentClassification?)x.SecrecyLevel)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Moves these records from SAP to EAP; returns the ids that were on SAP, trashed ones included.</summary>
    internal static Task<List<string>> SapToEapAsync(AppDbContext db, string entityType, List<string> ids,
        CancellationToken cancellationToken)
        => entityType switch
        {
            nameof(Person) => SapToEapAsync(db.People, ids, cancellationToken),
            nameof(Faction) => SapToEapAsync(db.Factions, ids, cancellationToken),
            nameof(PersonGroup) => SapToEapAsync(db.PersonGroups, ids, cancellationToken),
            nameof(Party) => SapToEapAsync(db.Parties, ids, cancellationToken),
            nameof(DrugRoute) => SapToEapAsync(db.DrugRoutes, ids, cancellationToken),
            nameof(Operation) => SapToEapAsync(db.Operations, ids, cancellationToken),
            nameof(Case) => SapToEapAsync(db.Cases, ids, cancellationToken),
            nameof(Document) => SapToEapAsync(db.Documents, ids, cancellationToken),
            nameof(LibraryFile) => SapToEapAsync(db.LibraryFiles, ids, cancellationToken),
            _ => Task.FromResult(new List<string>()),
        };

    private static async Task<List<string>> SapToEapAsync<T>(IQueryable<T> set, List<string> ids, CancellationToken cancellationToken)
        where T : class, IClassifiableRecord
    {
        if (ids.Count == 0)
        {
            return [];
        }
        var onSap = set.IgnoreQueryFilters().Where(x => ids.Contains(x.Id) && x.SecrecyLevel == DocumentClassification.Sap);
        var moved = await onSap.Select(x => x.Id).ToListAsync(cancellationToken);
        // both levels mirror alike
        await onSap.ExecuteUpdateAsync(s => s.SetProperty(
            x => EF.Property<DocumentClassification>(x, nameof(IClassifiableRecord.SecrecyLevel)), DocumentClassification.Leadership), cancellationToken);
        return moved;
    }

    /// <summary>Of these references, the ones on a record or an entry of one the viewer may not see, trashed included.</summary>
    /// <remarks>For a line that outlives its target. A missing row counts as hidden, any other type is left out.</remarks>
    public static async Task<HashSet<(string Type, string Id)>> HiddenRefsAsync(AppDbContext db,
        IReadOnlyCollection<(string Type, string Id)> refs, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var hidden = new HashSet<(string Type, string Id)>();
        foreach (var group in refs.Distinct().GroupBy(r => r.Type))
        {
            if (LogVisibility.ReadableIds(db, group.Key, scope) is not { } readable)
            {
                continue;
            }
            var ids = group.Select(r => r.Id).ToList();
            var seen = await readable.Where(id => ids.Contains(id)).ToListAsync(cancellationToken);
            hidden.UnionWith(ids.Except(seen, StringComparer.Ordinal).Select(id => (group.Key, id)));
        }
        return hidden;
    }

    /// <summary>Agents who may read a record at this level: the same rule as <see cref="OnlyVisible{T}(IQueryable{T}, AppDbContext, ClearanceScope)"/> in agent terms.</summary>
    /// <remarks>
    /// Only active in-house accounts. TRU follows the division exactly as the login claim derives it, so a stale
    /// stored flag answers the same here as at sign-in. A document also needs its taskforce and exclusion layers,
    /// and a document that is missing or trashed has no recipients.
    /// </remarks>
    public static IQueryable<Agent> WhoMaySee(this IQueryable<Agent> agents, AppDbContext db, string entityType,
        string entityId, DocumentClassification level, DateTime utcNow)
    {
        var cleared = ByLevel(agents.Where(a => a.Status == AgentStatus.Active && a.PartnerAgency == null),
            db, entityType, entityId, level, utcNow);
        if (entityType != nameof(Document))
        {
            return cleared;
        }
        // DocumentVisibility layers 2 and 3
        var leadership = RankRules.LeadershipFloor;
        return cleared
            .Where(a => db.Documents.Any(d => d.Id == entityId && (d.OwnerTaskforceId == null
                || a.IsAdmin || a.Rank >= leadership
                || db.TaskforceAgents.Any(ta => ta.TaskforceId == d.OwnerTaskforceId && ta.AgentId == a.Id))))
            .Where(a => a.IsAdmin || !db.DocumentAccessExclusions.Any(x => x.DocumentId == entityId && x.AgentId == a.Id));
    }

    /// <summary>The clearance layer of <see cref="WhoMaySee"/>, without the two layers of a document.</summary>
    internal static IQueryable<Agent> ByLevel(IQueryable<Agent> active, AppDbContext db, string entityType,
        string entityId, DocumentClassification level, DateTime utcNow)
    {
        var board = DivisionRules.BoardFloor;
        var hrtFloor = DivisionRules.HrtMinimumRank;
        switch (level)
        {
            case DocumentClassification.None:
                return active;
            case DocumentClassification.Fap:
                return active.Where(a => a.Rank != null || a.IsAdmin || a.IsTeamLead);
            case DocumentClassification.Leadership:
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead);
            case DocumentClassification.Tru:
                // DivisionRules.IsTru(Of(agent)) in SQL
                return active.Where(a => a.Rank >= board || a.IsAdmin || a.IsTeamLead
                    || (a.Rank >= hrtFloor && a.Rank < board
                        && (a.Division == Division.Hrt || (a.Division == null && a.IsTRU)))
                    || (a.Rank != null && db.AgentClearanceGrants.Any(g => g.AgentId == a.Id
                        && g.Program == ClearanceProgram.Rap && (g.ValidUntil == null || g.ValidUntil > utcNow))));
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
