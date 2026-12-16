using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data.Entities.Search;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Search;

/// <summary>Rebuilds the search side-index in the same save, only when an indexed field changed; runs after the audit interceptor.</summary>
public sealed class SearchIndexInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } ctx)
        {
            var (delete, insert) = Plan(ctx);
            if (delete.Count > 0)
            {
                var keyIds = ctx.Set<SearchPhoneticKey>().Where(r => delete.Contains(r.SourceId)).Select(r => r.Id).ToList();
                var stemIds = ctx.Set<SearchStemToken>().Where(r => delete.Contains(r.SourceId)).Select(r => r.Id).ToList();
                RemoveStubs(ctx, keyIds, stemIds);
            }
            AddRows(ctx, insert);
        }
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } ctx)
        {
            var (delete, insert) = Plan(ctx);
            if (delete.Count > 0)
            {
                var keyIds = await ctx.Set<SearchPhoneticKey>().Where(r => delete.Contains(r.SourceId)).Select(r => r.Id).ToListAsync(cancellationToken);
                var stemIds = await ctx.Set<SearchStemToken>().Where(r => delete.Contains(r.SourceId)).Select(r => r.Id).ToListAsync(cancellationToken);
                RemoveStubs(ctx, keyIds, stemIds);
            }
            AddRows(ctx, insert);
        }
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    // purge and insert
    private static (HashSet<string> Delete, List<SearchIndexRow> Insert) Plan(DbContext ctx)
    {
        ctx.ChangeTracker.DetectChanges();
        var delete = new HashSet<string>(StringComparer.Ordinal);
        var insert = new List<SearchIndexRow>();
        foreach (var entry in ctx.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                || entry.Entity is AuditLog
                || SearchIndexProjection.IndexedFields(entry.Metadata.ClrType) is not { } fields)
            {
                continue;
            }
            if (entry.State == EntityState.Modified && !AnyFieldChanged(entry, fields))
            {
                continue;
            }
            if (SearchIndexProjection.For(entry.Entity) is not { } row)
            {
                continue;
            }
            if (entry.State != EntityState.Added)
            {
                delete.Add(row.SourceId);
            }
            if (entry.State != EntityState.Deleted)
            {
                insert.Add(row);
            }
        }
        return (delete, insert);
    }

    private static bool AnyFieldChanged(EntityEntry entry, IReadOnlySet<string> fields)
    {
        foreach (var name in fields)
        {
            var property = entry.Property(name);
            if (property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
            {
                return true;
            }
        }
        return false;
    }

    private static void RemoveStubs(DbContext ctx, List<long> keyIds, List<long> stemIds)
    {
        RemoveByIds<SearchPhoneticKey>(ctx, keyIds, id => new SearchPhoneticKey { Id = id }, r => r.Id);
        RemoveByIds<SearchStemToken>(ctx, stemIds, id => new SearchStemToken { Id = id }, r => r.Id);
    }

    // tracked rows first
    private static void RemoveByIds<T>(DbContext ctx, List<long> ids, Func<long, T> stub, Func<T, long> idOf)
        where T : class
    {
        var tracked = ctx.ChangeTracker.Entries<T>().Where(e => e.State != EntityState.Added).ToDictionary(e => idOf(e.Entity));
        foreach (var id in ids)
        {
            if (tracked.TryGetValue(id, out var entry))
            {
                entry.State = EntityState.Deleted;
            }
            else
            {
                ctx.Remove(stub(id));
            }
        }
    }

    private static void AddRows(DbContext ctx, List<SearchIndexRow> insert)
    {
        foreach (var row in insert)
        {
            foreach (var key in row.PhoneticKeys)
            {
                ctx.Add(new SearchPhoneticKey { EntityType = row.EntityType, EntityId = row.EntityId, SourceId = row.SourceId, Key = key });
            }
            foreach (var stem in row.Stems)
            {
                ctx.Add(new SearchStemToken { EntityType = row.EntityType, EntityId = row.EntityId, SourceId = row.SourceId, Stem = stem });
            }
        }
    }
}
