using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Usage;

namespace NOOSE_Website.Services.Usage;

/// <summary>Writes the in-memory load timings to the database and drops expired rows. Called by the worker only.</summary>
/// <remarks>No actor, guard or audit, like the usage counters; the rows carry no agent.</remarks>
public interface ILoadTimeStore
{
    /// <summary>Writes what the collector gained since the last call; a failure leaves it queued.</summary>
    Task FlushAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes rows older than <see cref="LoadTimeRules.RetentionDays"/>; returns how many.</summary>
    Task<int> PurgeAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ILoadTimeStore" />
public sealed class LoadTimeStore(IDbContextFactory<AppDbContext> dbFactory, LoadTimeCollector collector) : ILoadTimeStore
{
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        var deltas = collector.Snapshot();
        if (deltas.Count == 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var delta in deltas)
        {
            await UpsertAsync(db, delta, cancellationToken);
            collector.Acknowledge(delta);
        }
    }

    private static async Task UpsertAsync(AppDbContext db, LoadTimeDelta delta, CancellationToken cancellationToken)
    {
        if (await UpdateAsync(db, delta, cancellationToken) > 0)
        {
            return;
        }

        try
        {
            db.LoadTimeDays.Add(new LoadTimeDay
            {
                Day = delta.Day, Kind = delta.Kind, Key = delta.Key, Build = delta.Build, Band = delta.Band,
                Count = delta.Count, ReadyMsSum = delta.ReadyMs, FirstMsSum = delta.FirstMs,
                QueriesSum = delta.Queries, DbMsSum = delta.DbMs,
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            // lost race
            if (await UpdateAsync(db, delta, cancellationToken) == 0)
            {
                throw;
            }
        }
    }

    private static Task<int> UpdateAsync(AppDbContext db, LoadTimeDelta d, CancellationToken cancellationToken)
        => db.LoadTimeDays
            .Where(r => r.Day == d.Day && r.Kind == d.Kind && r.Key == d.Key && r.Build == d.Build && r.Band == d.Band)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Count, r => r.Count + d.Count)
                .SetProperty(r => r.ReadyMsSum, r => r.ReadyMsSum + d.ReadyMs)
                .SetProperty(r => r.FirstMsSum, r => r.FirstMsSum + d.FirstMs)
                .SetProperty(r => r.QueriesSum, r => r.QueriesSum + d.Queries)
                .SetProperty(r => r.DbMsSum, r => r.DbMsSum + d.DbMs), cancellationToken);

    public async Task<int> PurgeAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var cutoff = UsageCollector.DayOf(nowUtc).AddDays(-(LoadTimeRules.RetentionDays - 1));
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.LoadTimeDays.Where(r => r.Day < cutoff).ExecuteDeleteAsync(cancellationToken);
    }
}
