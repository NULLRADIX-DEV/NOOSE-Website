using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure;

/// <summary>Bumps <see cref="PartnerReleaseGeneration"/> after a save that touched an input of the partner release sets.</summary>
/// <remarks>
/// Bumps after the save and again when an explicit transaction around it commits: before that commit a fresh read
/// still sees the old rows. A rollback costs at most one needless reload. Bulk SQL passes no interceptor, so
/// those paths call <see cref="PartnerReleaseGeneration.Bump"/> themselves.
/// </remarks>
public sealed class PartnerReleaseInterceptor(PartnerReleaseGeneration generation) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    /// <summary>Entity types whose rows feed the release sets; every investigation type counts as well.</summary>
    public static readonly IReadOnlySet<Type> WatchedTypes = new HashSet<Type>
    {
        typeof(PartnerShare), typeof(PartnerUnitShare), typeof(PartnerReleaseRule), typeof(PartnerUnitReleaseRule),
        typeof(PartnerUnit), typeof(PartnerAgencyProfile), typeof(TaskforcePartnerAgency), typeof(TaskforceAgent),
        typeof(Taskforce), typeof(Agent),
    };

    /// <summary>Account columns that move a partner; other account edits leave the sets alone.</summary>
    public static readonly IReadOnlySet<string> AgentColumns = new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(Agent.PartnerAgency), nameof(Agent.PartnerUnitId), nameof(Agent.IsPartnerUnitLead),
    };

    private readonly ConditionalWeakTable<DbContext, State> _state = new();

    /// <summary>True if a row of this type can change a release set.</summary>
    public static bool Watches(Type type)
        => WatchedTypes.Contains(type) || type.Name.StartsWith("Investigation", StringComparison.Ordinal);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Saved(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Saved(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Saved(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Ended(eventData.Context, committed: true);

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Ended(eventData.Context, committed: true);
        return Task.CompletedTask;
    }

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => Ended(eventData.Context, committed: false);

    public Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Ended(eventData.Context, committed: false);
        return Task.CompletedTask;
    }

    public void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData) => Ended(eventData.Context, committed: false);

    public Task TransactionFailedAsync(DbTransaction transaction, TransactionErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Ended(eventData.Context, committed: false);
        return Task.CompletedTask;
    }

    /// <summary>Notes whether this save carries a row that feeds the release sets.</summary>
    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
        var touches = context.ChangeTracker.Entries().Any(e => e.State switch
        {
            EntityState.Added or EntityState.Deleted => Watches(e.Metadata.ClrType),
            EntityState.Modified when e.Entity is Agent => e.Properties.Any(p => p.IsModified && AgentColumns.Contains(p.Metadata.Name)),
            EntityState.Modified => Watches(e.Metadata.ClrType),
            _ => false,
        });
        // nested audit save
        _state.GetOrCreateValue(context).Saving |= touches;
    }

    /// <summary>Bumps on success and on failure alike: a failed nested save may follow a committed one.</summary>
    private void Saved(DbContext? context)
    {
        if (context is null || !_state.TryGetValue(context, out var state) || !state.Saving)
        {
            return;
        }
        state.Saving = false;
        // inside a transaction
        if (context.Database.CurrentTransaction is not null)
        {
            state.AwaitsCommit = true;
        }
        generation.Bump();
    }

    private void Ended(DbContext? context, bool committed)
    {
        if (context is null || !_state.TryGetValue(context, out var state) || !state.AwaitsCommit)
        {
            return;
        }
        state.AwaitsCommit = false;
        if (committed)
        {
            generation.Bump();
        }
    }

    /// <summary>Per-context flags between saving, saved and the end of a transaction.</summary>
    private sealed class State
    {
        public bool Saving { get; set; }

        public bool AwaitsCommit { get; set; }
    }
}
