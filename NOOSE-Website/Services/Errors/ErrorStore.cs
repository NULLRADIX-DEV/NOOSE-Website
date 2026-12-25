using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Errors;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services.Errors;

/// <summary>Writes the counted errors and drops expired ones; worker only.</summary>
/// <remarks>No actor, guard or audit, like the usage counters; the rows carry no agent.</remarks>
public interface IErrorStore
{
    /// <summary>Writes what the collector gained since the last call; a failure leaves it queued.</summary>
    Task FlushAsync(CancellationToken ct = default);

    /// <summary>Deletes what is older than <see cref="ErrorRules.RetentionDays"/>; returns how many rows.</summary>
    Task<int> PurgeAsync(DateTime nowUtc, CancellationToken ct = default);
}

/// <inheritdoc cref="IErrorStore" />
public sealed class ErrorStore(IDbContextFactory<AppDbContext> dbFactory, ErrorCollector collector, string? build = null) : IErrorStore
{
    private readonly string _build = ErrorCollector.Clip(build ?? AppBuild.Name, 20);

    public async Task FlushAsync(CancellationToken ct = default)
    {
        var deltas = collector.Snapshot();
        if (deltas.Count == 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        foreach (var delta in deltas)
        {
            // group before days
            await SaveGroupAsync(db, delta, ct);
            await SaveDayAsync(db, delta, ct);
            collector.Acknowledge(delta);
        }
    }

    public async Task<int> PurgeAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        var seenBefore = nowUtc.AddDays(-ErrorRules.RetentionDays);
        var cutoff = UsageCollector.DayOf(nowUtc).AddDays(-(ErrorRules.RetentionDays - 1));
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stale = db.ErrorGroups.Where(g => g.LastSeenUtc < seenBefore).Select(g => g.Number);
        var days = await db.ErrorDays
            .Where(d => d.Day < cutoff || stale.Contains(d.Number))
            .ExecuteDeleteAsync(ct);
        var groups = await db.ErrorGroups.Where(g => g.LastSeenUtc < seenBefore).ExecuteDeleteAsync(ct);
        return days + groups;
    }

    private async Task SaveGroupAsync(AppDbContext db, ErrorDelta delta, CancellationToken ct)
    {
        if (await UpdateGroupAsync(db, delta, ct) > 0)
        {
            return;
        }

        var sample = delta.Sample;
        try
        {
            db.ErrorGroups.Add(new ErrorGroup
            {
                Number = sample.Number, Type = sample.Type, Place = sample.Place, Text = sample.Text,
                Trace = sample.Trace, Page = sample.Page, Status = ErrorStatus.Open,
                FirstSeenUtc = delta.FirstSeenUtc, FirstBuild = _build,
                LastSeenUtc = delta.LastSeenUtc, LastBuild = _build,
            });
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            // lost race
            if (await UpdateGroupAsync(db, delta, ct) == 0)
            {
                throw;
            }
        }
    }

    private async Task<int> UpdateGroupAsync(AppDbContext db, ErrorDelta delta, CancellationToken ct)
    {
        var sample = delta.Sample;
        var group = db.ErrorGroups.Where(g => g.Number == sample.Number);
        var stored = await group.Select(g => new { g.Status, g.ResolvedBuild }).FirstOrDefaultAsync(ct);
        if (stored is null)
        {
            return 0;
        }

        if (stored.Status == ErrorStatus.Done && AppBuild.IsNewer(_build, stored.ResolvedBuild))
        {
            // unless changed meanwhile
            await group
                .Where(g => g.Status == ErrorStatus.Done && g.ResolvedBuild == stored.ResolvedBuild)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(g => g.Status, ErrorStatus.Open)
                    .SetProperty(g => g.Returned, true), ct);
        }

        return await group.ExecuteUpdateAsync(s => s
            .SetProperty(g => g.Type, sample.Type)
            .SetProperty(g => g.Place, sample.Place)
            .SetProperty(g => g.Text, sample.Text)
            .SetProperty(g => g.Trace, sample.Trace)
            .SetProperty(g => g.Page, g => sample.Page ?? g.Page)
            .SetProperty(g => g.LastSeenUtc, delta.LastSeenUtc)
            .SetProperty(g => g.LastBuild, _build), ct);
    }

    private static async Task SaveDayAsync(AppDbContext db, ErrorDelta delta, CancellationToken ct)
    {
        if (await UpdateDayAsync(db, delta, ct) > 0)
        {
            return;
        }

        try
        {
            db.ErrorDays.Add(new ErrorDay { Number = delta.Sample.Number, Day = delta.Day, Count = delta.Count });
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            // lost race
            if (await UpdateDayAsync(db, delta, ct) == 0)
            {
                throw;
            }
        }
    }

    private static Task<int> UpdateDayAsync(AppDbContext db, ErrorDelta delta, CancellationToken ct)
    {
        var number = delta.Sample.Number;
        return db.ErrorDays
            .Where(d => d.Number == number && d.Day == delta.Day)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Count, d => d.Count + delta.Count), ct);
    }
}
