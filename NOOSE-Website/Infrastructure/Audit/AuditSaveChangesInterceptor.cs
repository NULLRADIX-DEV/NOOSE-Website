using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Audit;

/// <summary>Stamps auditable entities, converts hard-deletes to soft-deletes, and writes audit logs in the same save.</summary>
public class AuditSaveChangesInterceptor(ICurrentUserService currentUserService) : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, PerSave> _pending = new();

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            var user = await currentUserService.GetAsync();
            Collect(eventData.Context, user);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            var user = currentUserService.Get();
            Collect(eventData.Context, user);
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await WritePendingAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        WritePending(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Discard(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    /// <summary>Drops what an earlier attempt left on the context: its tracked audit rows and its deferred entries.</summary>
    private void Discard(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var state))
        {
            return;
        }
        _pending.Remove(context);
        foreach (var row in state.Rows)
        {
            var entry = context.Entry(row);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private void Collect(DbContext context, CurrentUserInfo user)
    {
        Discard(context);
        var state = StampAndCollect(context, user);
        context.Set<AuditLog>().AddRange(state.Rows);
        if (state.Rows.Count > 0 || state.Deferred.Count > 0)
        {
            _pending.AddOrUpdate(context, state);
        }
    }

    private async Task WritePendingAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (!TryTakePending(context, out var ctx, out var logs))
        {
            return;
        }
        ctx.Set<AuditLog>().AddRange(logs);
        await ctx.SaveChangesAsync(cancellationToken);
    }

    private void WritePending(DbContext? context)
    {
        if (!TryTakePending(context, out var ctx, out var logs))
        {
            return;
        }
        ctx.Set<AuditLog>().AddRange(logs);
        ctx.SaveChanges();
    }

    /// <summary>Takes deferred audit entries for a context exactly once; re-entrant saves return an empty list.</summary>
    private bool TryTakePending(DbContext? context, out DbContext ctx, out List<AuditLog> logs)
    {
        ctx = context!;
        logs = new List<AuditLog>();
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return false;
        }
        _pending.Remove(context);
        if (pending.Deferred.Count == 0)
        {
            return false;
        }
        logs = pending.Deferred.Select(p => p.ToAuditLog()).ToList();
        return true;
    }

    private static PerSave StampAndCollect(DbContext context, CurrentUserInfo user)
    {
        context.ChangeTracker.DetectChanges();
        var now = DateTime.UtcNow;
        var state = new PerSave();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditLog or AccessLog)
            {
                continue;
            }

            var originalState = entry.State;

            if (entry.Entity is IAuditable auditable)
            {
                if (originalState == EntityState.Added)
                {
                    auditable.CreatedAt = now;
                    auditable.CreatedById = user.Id;
                }
                else if (originalState == EntityState.Modified)
                {
                    auditable.ModifiedAt = now;
                    auditable.ModifiedById = user.Id;
                }
            }

            var isRestoration = false;
            if (originalState == EntityState.Deleted && entry.Entity is ISoftDelete soft)
            {
                entry.State = EntityState.Modified;
                soft.IsDeleted = true;
                soft.DeletedAt = now;
                soft.DeletedById = user.Id;
            }
            else if (originalState == EntityState.Modified && entry.Entity is ISoftDelete
                     && entry.Property(nameof(ISoftDelete.IsDeleted)) is { IsModified: true } flag
                     && flag.OriginalValue is true && flag.CurrentValue is false)
            {
                isRestoration = true;
            }

            // services log names
            if (entry.Entity is not IAuditable || entry.Entity is SapGrant or AgentClearanceGrant)
            {
                continue;
            }

            var action = originalState switch
            {
                EntityState.Added => AuditAction.Created,
                EntityState.Deleted => AuditAction.Deleted,
                EntityState.Modified when entry.Entity is ISoftDelete s && s.IsDeleted => AuditAction.Deleted,
                EntityState.Modified when isRestoration => AuditAction.Restored,
                EntityState.Modified => AuditAction.Modified,
                _ => (AuditAction?)null,
            };

            if (action is null)
            {
                continue;
            }

            var audit = new PendingAudit(entry, action.Value, now, user);
            if (audit.KeyIsFinal)
            {
                state.Rows.Add(audit.ToAuditLog());
            }
            else
            {
                state.Deferred.Add(audit);
            }
        }

        return state;
    }

    /// <summary>Audit rows added to one save, plus the entries whose key exists only after it.</summary>
    private sealed class PerSave
    {
        public List<AuditLog> Rows { get; } = [];

        public List<PendingAudit> Deferred { get; } = [];
    }

    /// <summary>Captures changed fields before save; reads the primary key when the row is built.</summary>
    private sealed class PendingAudit
    {
        private readonly EntityEntry _entry;
        private readonly AuditAction _action;
        private readonly DateTime _timestamp;
        private readonly CurrentUserInfo _user;
        private readonly Dictionary<string, object?[]> _changes = new();

        public PendingAudit(EntityEntry entry, AuditAction action, DateTime timestamp, CurrentUserInfo user)
        {
            _entry = entry;
            _action = action;
            _timestamp = timestamp;
            _user = user;

            if (action is AuditAction.Modified or AuditAction.Deleted or AuditAction.Restored)
            {
                var type = entry.Entity.GetType().Name;
                foreach (var prop in entry.Properties)
                {
                    // a redacted field still counts as changed; only its value stays out
                    if (prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue)
                        && !AuditRedaction.Hides(type, prop.Metadata.Name)
                        // the row has its own time
                        && !(entry.Entity is IEditableMessage && prop.Metadata.Name == nameof(IAuditable.ModifiedAt))
                        // logged as level
                        && !SecrecyMirror.IsLegacyFlag(entry.Entity, prop.Metadata.Name))
                    {
                        _changes[prop.Metadata.Name] = new[] { prop.OriginalValue, prop.CurrentValue };
                    }
                }
            }
        }

        /// <summary>False while the database still has to assign part of the primary key.</summary>
        public bool KeyIsFinal => !_entry.Properties.Any(p => p.Metadata.IsPrimaryKey() && p.IsTemporary);

        public AuditLog ToAuditLog() => new()
        {
            Timestamp = _timestamp,
            AgentId = _user.Id,
            AgentName = _user.Name,
            EntityType = _entry.Entity.GetType().Name,
            EntityId = KeyString(_entry),
            Action = _action,
            ChangesJson = _changes.Count > 0 ? JsonSerializer.Serialize(_changes) : null,
        };

        private static string KeyString(EntityEntry entry)
        {
            var key = entry.Metadata.FindPrimaryKey();
            if (key is null)
            {
                return string.Empty;
            }

            var values = key.Properties.Select(p => entry.Property(p.Name).CurrentValue?.ToString() ?? "");
            return string.Join(",", values);
        }
    }
}
