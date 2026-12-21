using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ISapGrantService" />
public class SapGrantService(IDbContextFactory<AppDbContext> dbFactory) : ISapGrantService
{
    /// <summary>Change-log field naming the agents who joined; printed verbatim.</summary>
    public const string AddedField = "SAP-Liste aufgenommen";

    /// <summary>Change-log field naming the agents who left; printed verbatim.</summary>
    public const string RemovedField = "SAP-Liste entfernt";

    /// <summary>Refusal of a SAP record without any agent.</summary>
    public const string EmptyList = "Eine SAP-Akte braucht mindestens einen Agenten.";

    public async Task<IReadOnlyList<SapMemberView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        // unknown types read as visible
        if (!RecordVisibility.CarriesLevel(entityType))
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, entityType, entityId, ViewerScope.From(viewer), cancellationToken))
        {
            return [];
        }
        return await db.SapGrants.AsNoTracking()
            .Where(g => g.EntityType == entityType && g.EntityId == entityId)
            .Join(db.Users.OnlySelectable(), g => g.AgentId, u => u.Id, (g, u) => new { u.Id, u.Codename, g.GrantedAt })
            .OrderBy(m => m.Codename)
            .Select(m => new SapMemberView(m.Id, m.Codename, m.GrantedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task SetInSaveAsync(AppDbContext db, string entityType, string entityId, DocumentClassification newLevel,
        IReadOnlyList<string>? agentIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var rows = await RowsAsync(db, entityType, entityId, cancellationToken);
        if (newLevel != DocumentClassification.Sap)
        {
            db.SapGrants.RemoveRange(rows);
            await NoteAsync(db, entityId, [], AgentIds(rows), actor, cancellationToken);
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
        await NoteAsync(db, entityId, added, AgentIds(removed), actor, cancellationToken);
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
            await NoteAsync(db, sourceId, [], left, actor, cancellationToken);
            await NoteAsync(db, targetId, [], AgentIds(target), actor, cancellationToken);
            return;
        }

        // elsewhere rows are leftovers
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
        await NoteAsync(db, sourceId, [], left, actor, cancellationToken);
        await NoteAsync(db, targetId, joined, AgentIds(stale).Except(joined, StringComparer.Ordinal).ToList(), actor,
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
    private static async Task NoteAsync(AppDbContext db, string entityId, List<string> added, List<string> removed,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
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

        var changes = new Dictionary<string, object?[]>();
        if (added.Count > 0)
        {
            changes[AddedField] = [null, Names(added)];
        }
        if (removed.Count > 0)
        {
            changes[RemovedField] = [Names(removed), null];
        }
        db.AuditLogs.Add(ManualAudit.Row(nameof(SapGrant), entityId, AuditAction.Modified, actor, changes));
    }
}
