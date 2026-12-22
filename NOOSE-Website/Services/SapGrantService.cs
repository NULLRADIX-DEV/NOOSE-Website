using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ISapGrantService" />
public class SapGrantService(IDbContextFactory<AppDbContext> dbFactory, ILogger<SapGrantService>? logger = null) : ISapGrantService
{
    /// <summary>Change-log field naming the agents who joined; printed verbatim.</summary>
    public const string AddedField = "SAP-Liste aufgenommen";

    /// <summary>Change-log field naming the agents who left; printed verbatim.</summary>
    public const string RemovedField = "SAP-Liste entfernt";

    /// <summary>Change-log field naming the kind of record the list belongs to; its id alone does not tell.</summary>
    public const string RecordTypeField = "Aktenart";

    /// <summary>Refusal of a SAP record without any agent.</summary>
    public const string EmptyList = "Eine SAP-Akte braucht mindestens einen Agenten.";

    public async Task<IReadOnlyList<SapMemberView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        // no list
        if (!RecordVisibility.CarriesLevel(entityType))
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, entityType, entityId, ViewerScope.From(viewer), cancellationToken))
        {
            return [];
        }
        return await MembersQuery(db, entityType, entityId).ToListAsync(cancellationToken);
    }

    /// <summary>The list by codename without any check on the reader.</summary>
    public static IQueryable<SapMemberView> MembersQuery(AppDbContext db, string entityType, string entityId)
    {
        var selectable = db.Users.OnlySelectable();
        return db.SapGrants.AsNoTracking()
            .Where(g => g.EntityType == entityType && g.EntityId == entityId)
            // supervision never shown
            .Join(db.Users.Where(u => !u.IsTeamLead), g => g.AgentId, u => u.Id,
                (g, u) => new { u.Id, u.Codename, g.GrantedAt, Selectable = selectable.Any(s => s.Id == u.Id) })
            .OrderBy(m => m.Codename).ThenBy(m => m.Id)
            .Select(m => new SapMemberView(m.Id, m.Codename, m.GrantedAt, m.Selectable));
    }

    public async Task UpdateAsync(string entityType, string entityId, IReadOnlyList<string> before,
        IReadOnlyList<string> after, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await Permission.RequireMaySeeClassifiedAsync(db, actor, entityType, entityId, cancellationToken);
        if (await RecordVisibility.LiveLevelAsync(db, entityType, entityId, cancellationToken) != DocumentClassification.Sap)
        {
            throw new InvalidOperationException("Die Akte hat keine SAP-Liste mehr. Lade die Seite neu.");
        }

        // locks the list
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var held = AgentIds(await RowsAsync(db, entityType, entityId, cancellationToken));
        var wanted = held.Except(before.Except(after, StringComparer.Ordinal), StringComparer.Ordinal)
            .Union(after.Except(before, StringComparer.Ordinal), StringComparer.Ordinal).ToList();
        await SetInSaveAsync(db, entityType, entityId, DocumentClassification.Sap, wanted, actor, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsParallelChange(ex))
        {
            throw new InvalidOperationException("Die SAP-Liste wurde gerade geändert. Öffne sie noch einmal.", ex);
        }
        catch (DbUpdateException ex)
        {
            logger?.LogError(ex, "Saving the SAP list of {EntityType} {EntityId} failed.", entityType, entityId);
            throw;
        }
    }

    /// <summary>Someone else saved the same list at once and won.</summary>
    private static bool IsParallelChange(DbUpdateException ex)
        => ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry or MySqlErrorCode.LockDeadlock };

    public async Task SetInSaveAsync(AppDbContext db, string entityType, string entityId, DocumentClassification newLevel,
        IReadOnlyList<string>? agentIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var rows = await RowsAsync(db, entityType, entityId, cancellationToken);
        if (newLevel != DocumentClassification.Sap)
        {
            db.SapGrants.RemoveRange(rows);
            await NoteAsync(db, entityType, entityId, [], AgentIds(rows), actor, cancellationToken);
            return;
        }

        // before this save
        var stays = await IsStoredSapAsync(db, entityType, entityId, cancellationToken);
        if (stays && agentIds is null)
        {
            return;
        }

        var me = actor.GetAgentId();
        var held = AgentIds(rows);
        var wanted = (agentIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        if (stays)
        {
            Permission.RequireSapListEdit(actor, me is not null && held.Contains(me));
        }
        else
        {
            Permission.RequireWriteAccess(actor);
            Permission.RequireMayAssignClassification(actor, DocumentClassification.Sap);
        }
        if (stays && wanted.Count > 0 && wanted.SetEquals(held))
        {
            return;
        }

        var selectable = await db.Users.OnlySelectable()
            .Where(u => wanted.Contains(u.Id) || (!stays && u.Id == me))
            .Select(u => u.Id).ToListAsync(cancellationToken);
        // supervision never listed
        if (!stays && me is not null && selectable.Contains(me))
        {
            wanted.Add(me);
        }
        // nobody left
        if (selectable.Count == 0)
        {
            throw new InvalidOperationException(EmptyList);
        }
        var added = wanted.Except(held, StringComparer.Ordinal).ToList();
        if (added.Except(selectable, StringComparer.Ordinal).Any())
        {
            throw new InvalidOperationException("Ein gewählter Agent wurde nicht gefunden oder ist nicht zuteilbar.");
        }

        var removed = rows.Where(g => !wanted.Contains(g.AgentId)).ToList();
        db.SapGrants.RemoveRange(removed);
        db.SapGrants.AddRange(added.Select(id => new SapGrant
        {
            EntityType = entityType,
            EntityId = entityId,
            AgentId = id,
            GrantedById = me,
            GrantedAt = DateTime.UtcNow,
        }));
        await NoteAsync(db, entityType, entityId, added, AgentIds(removed), actor, cancellationToken);
    }

    public async Task MergeInSaveAsync(AppDbContext db, string entityType, string sourceId, string targetId,
        DocumentClassification mergedLevel, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var source = await RowsAsync(db, entityType, sourceId, cancellationToken);
        var target = await RowsAsync(db, entityType, targetId, cancellationToken);
        var left = AgentIds(source);
        if (mergedLevel != DocumentClassification.Sap)
        {
            db.SapGrants.RemoveRange(source);
            db.SapGrants.RemoveRange(target);
            await NoteAsync(db, entityType, sourceId, [], left, actor, cancellationToken);
            await NoteAsync(db, entityType, targetId, [], AgentIds(target), actor, cancellationToken);
            return;
        }

        // leftover rows
        var kept = await IsStoredSapAsync(db, entityType, targetId, cancellationToken) ? target : [];
        var held = AgentIds(kept).ToHashSet(StringComparer.Ordinal);
        var moved = await IsStoredSapAsync(db, entityType, sourceId, cancellationToken)
            ? source.Where(g => !held.Contains(g.AgentId)).ToList()
            : [];
        var stale = target.Except(kept).ToList();
        db.SapGrants.RemoveRange(source.Except(moved));
        db.SapGrants.RemoveRange(stale);
        foreach (var row in moved)
        {
            // keeps the granter
            row.EntityId = targetId;
        }
        var joined = AgentIds(moved);
        await NoteAsync(db, entityType, sourceId, [], left, actor, cancellationToken);
        await NoteAsync(db, entityType, targetId, joined, AgentIds(stale).Except(joined, StringComparer.Ordinal).ToList(), actor,
            cancellationToken);
    }

    /// <summary>The database still holds SAP for the record; a level only set in memory does not count.</summary>
    private static async Task<bool> IsStoredSapAsync(AppDbContext db, string entityType, string entityId,
        CancellationToken cancellationToken)
        => await RecordVisibility.StoredLevelAsync(db, entityType, entityId, cancellationToken) == DocumentClassification.Sap;

    private static Task<List<SapGrant>> RowsAsync(AppDbContext db, string entityType, string entityId,
        CancellationToken cancellationToken)
        => db.SapGrants.Where(g => g.EntityType == entityType && g.EntityId == entityId).ToListAsync(cancellationToken);

    private static List<string> AgentIds(IEnumerable<SapGrant> rows) => rows.Select(g => g.AgentId).ToList();

    /// <summary>Audit row naming who joined and left; filed under the record's id, not the row's.</summary>
    private static async Task NoteAsync(AppDbContext db, string entityType, string entityId, List<string> added,
        List<string> removed, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var ids = added.Concat(removed).ToList();
        if (ids.Count == 0)
        {
            return;
        }
        var names = await db.Users.Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Codename })
            .ToDictionaryAsync(u => u.Id, u => u.Codename, cancellationToken);
        string Names(List<string> agents)
            => string.Join(", ", agents.Select(id => names.GetValueOrDefault(id, id)).Order(StringComparer.CurrentCultureIgnoreCase));

        db.AuditLogs.Add(Row(entityType, entityId, added.Count > 0 ? Names(added) : null,
            removed.Count > 0 ? Names(removed) : null, actor));
    }

    private static AuditLog Row(string entityType, string entityId, string? added, string? removed, ClaimsPrincipal actor)
    {
        var changes = new Dictionary<string, object?[]> { [RecordTypeField] = [null, AuditEntityDisplay.Label(entityType)] };
        if (added is not null)
        {
            changes[AddedField] = [null, added];
        }
        if (removed is not null)
        {
            changes[RemovedField] = [removed, null];
        }
        return ManualAudit.Row(nameof(SapGrant), entityId, AuditAction.Modified, actor, changes);
    }

    /// <summary>The records whose list names this agent.</summary>
    internal static async Task<List<(string Type, string Id)>> SeatsAsync(AppDbContext db, string agentId,
        CancellationToken cancellationToken)
        => (await db.SapGrants.AsNoTracking().Where(g => g.AgentId == agentId)
                .Select(g => new { g.EntityType, g.EntityId }).ToListAsync(cancellationToken))
            .Select(g => (g.EntityType, g.EntityId)).ToList();

    /// <summary>After a deleted account left these lists; returns the log rows, saved by the caller.</summary>
    /// <remarks>A record without another member moves to EAP: the same readers as before, and no empty list.</remarks>
    internal static async Task<List<AuditLog>> SeatsClearedAsync(AppDbContext db, List<(string Type, string Id)> seats,
        string codename, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var log = seats.Select(s => Row(s.Type, s.Id, null, codename, actor)).ToList();
        foreach (var group in seats.GroupBy(s => s.Type, s => s.Id))
        {
            var ids = group.ToList();
            var held = await db.SapGrants.Where(g => g.EntityType == group.Key && ids.Contains(g.EntityId))
                .Select(g => g.EntityId).Distinct().ToListAsync(cancellationToken);
            foreach (var id in await RecordVisibility.SapToEapAsync(db, group.Key, ids.Except(held).ToList(), cancellationToken))
            {
                log.Add(ManualAudit.Row(group.Key, id, AuditAction.Modified, actor, ManualAudit.Change(
                    nameof(IClassifiableRecord.SecrecyLevel), (int)DocumentClassification.Sap, (int)DocumentClassification.Leadership)));
            }
        }
        return log;
    }
}
