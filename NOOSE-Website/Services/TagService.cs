using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ITagService" />
public class TagService(IDbContextFactory<AppDbContext> dbFactory, RareData rare) : ITagService
{
    public async Task<List<Tag>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var tags = await rare.GetAsync(RareData.Areas.Tags, async ct =>
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            return await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
        }, cancellationToken);
        return tags.Select(Copy).ToList();
    }

    private static Tag Copy(Tag t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Colour = t.Colour,
        CreatedAt = t.CreatedAt,
        CreatedById = t.CreatedById,
        ModifiedAt = t.ModifiedAt,
        ModifiedById = t.ModifiedById,
    };

    public async Task<List<TagUsage>> GetWithUsageAsync(ViewerScope viewer, CancellationToken cancellationToken = default)
    {
        var tags = await GetAllAsync(cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hidden = await LogVisibility.HiddenAsync(db, viewer, cancellationToken);
        var counts = await db.TagMappings
            .WithoutHidden(db, hidden, z => z.EntityType, z => z.EntityId)
            .GroupBy(z => z.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var map = counts.ToDictionary(x => x.TagId, x => x.Count);
        return tags.Select(t => new TagUsage(t, map.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task<Tag> CreateAsync(string name, string? colour, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        name = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Der Tag-Name darf nicht leer sein.");
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.Tags.AnyAsync(t => t.Name == name, cancellationToken))
        {
            throw new InvalidOperationException($"Ein Tag „{name}“ existiert bereits.");
        }

        var tag = new Tag { Name = name, Colour = colour.TrimToNull() };
        db.Tags.Add(tag);
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.Tags);
        return tag;
    }

    public async Task RefreshAsync(string tagId, string name, string? colour, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // any agent may create; renaming/recolouring is leadership/admin
        Permission.RequireLeadership(actor);

        name = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Der Tag-Name darf nicht leer sein.");
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == tagId, cancellationToken)
            ?? throw new InvalidOperationException("Tag nicht gefunden.");
        if (await db.Tags.AnyAsync(t => t.Id != tagId && t.Name == name, cancellationToken))
        {
            throw new InvalidOperationException($"Ein Tag „{name}“ existiert bereits.");
        }

        tag.Name = name;
        tag.Colour = colour.TrimToNull();
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.Tags);
    }

    public async Task DeleteAsync(string tagId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // hard delete removes the tag from all records; leadership/admin
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == tagId, cancellationToken);
        if (tag is null)
        {
            return;
        }
        // mappings removed via FK cascade
        db.Tags.Remove(tag);
        await db.SaveChangesAsync(cancellationToken);
        rare.Retire(RareData.Areas.Tags);
    }

    public async Task<List<Tag>> GetForRecordAsync(string entityType, string entityId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Tags
            .Where(t => db.TagMappings.Any(z => z.TagId == t.Id && z.EntityType == entityType && z.EntityId == entityId))
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task SetAsync(string entityType, string entityId, IEnumerable<string> tagIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var target = tagIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToHashSet();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await Permission.RequireMaySeeClassifiedAsync(db, actor, entityType, entityId, cancellationToken);
        var existing = await db.TagMappings
            .Where(z => z.EntityType == entityType && z.EntityId == entityId)
            .ToListAsync(cancellationToken);
        var existingIds = existing.Select(z => z.TagId).ToHashSet();

        var toRemove = existing.Where(z => !target.Contains(z.TagId)).ToList();
        var toSupplement = target
            .Where(id => !existingIds.Contains(id))
            .Select(id => new TagMapping { TagId = id, EntityType = entityType, EntityId = entityId })
            .ToList();

        if (toRemove.Count == 0 && toSupplement.Count == 0)
        {
            return;
        }

        db.TagMappings.RemoveRange(toRemove);
        db.TagMappings.AddRange(toSupplement);

        // TagMapping is not IAuditable → log the change against the record so it lands on its timeline
        var changedIds = toRemove.Select(z => z.TagId).Concat(toSupplement.Select(z => z.TagId)).Distinct().ToList();
        var names = await db.Tags.Where(t => changedIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var changes = new Dictionary<string, object?[]>();
        if (toSupplement.Count > 0)
        {
            changes["Tags hinzugefügt"] = new object?[] { null, string.Join(", ", toSupplement.Select(z => names.GetValueOrDefault(z.TagId, z.TagId))) };
        }
        if (toRemove.Count > 0)
        {
            changes["Tags entfernt"] = new object?[] { null, string.Join(", ", toRemove.Select(z => names.GetValueOrDefault(z.TagId, z.TagId))) };
        }
        db.AuditLogs.Add(ManualAudit.Row(entityType, entityId, AuditAction.Modified, actor, changes));

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<BatchOutcome> AddManyAsync(IReadOnlyCollection<(string Type, string Id)> records,
        IReadOnlyCollection<string> tagIds, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        var wanted = RecordBatch.Normalize(records);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var requested = tagIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        var tags = await db.Tags.Where(t => requested.Contains(t.Id))
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync(cancellationToken);
        if (tags.Count == 0)
        {
            throw new InvalidOperationException("Kein gültiges Stichwort gewählt.");
        }
        var tagIdSet = tags.Select(t => t.Id).ToList();

        var scope = ViewerScope.From(actor);
        var refused = 0;
        var visible = new List<(string Type, string Id)>();
        foreach (var r in wanted)
        {
            if (!RecordBatch.Taggable.Contains(r.Type)
                || !await RecordBatch.ExistsAndVisibleAsync(db, r.Type, r.Id, scope, cancellationToken))
            {
                refused++;
                continue;
            }
            visible.Add(r);
        }

        var ids = visible.Select(v => v.Id).Distinct().ToList();
        var present = (await db.TagMappings.AsNoTracking()
                .Where(z => ids.Contains(z.EntityId) && tagIdSet.Contains(z.TagId))
                .Select(z => new { z.EntityType, z.EntityId, z.TagId })
                .ToListAsync(cancellationToken))
            .Select(z => (z.EntityType, z.EntityId, z.TagId))
            .ToHashSet();

        var changed = 0;
        foreach (var (type, id) in visible)
        {
            // add only: a batch never takes a tag away
            var added = tags.Where(t => !present.Contains((type, id, t.Id))).ToList();
            if (added.Count == 0)
            {
                continue;
            }
            db.TagMappings.AddRange(added.Select(t => new TagMapping { TagId = t.Id, EntityType = type, EntityId = id }));
            // TagMapping is not IAuditable: log against the record, like SetAsync
            db.AuditLogs.Add(ManualAudit.Row(type, id, AuditAction.Modified, actor,
                new Dictionary<string, object?[]> { ["Tags hinzugefügt"] = [null, string.Join(", ", added.Select(t => t.Name))] }));
            changed++;
        }
        if (changed > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        return new BatchOutcome(changed, visible.Count - changed, refused);
    }
}
