using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Recalculates queued person scores one at a time.</summary>
public sealed class ThreatScoreWorker(ThreatScoreQueue queue, IServiceScopeFactory scopeFactory,
    ILogger<ThreatScoreWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await EnqueueStaleAsync(stoppingToken);
            await foreach (var id in queue.ReadAllAsync(stoppingToken))
            {
                await CalculateAsync(id, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    // scores queued when the app went down are gone; without this the page would show an old score as current
    // until the nightly sweep
    private async Task EnqueueStaleAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var db = await factory.CreateDbContextAsync(stoppingToken);
            foreach (var id in await StaleScoreIds(db).ToListAsync(stoppingToken))
            {
                queue.Enqueue(id);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // the nightly sweep still catches up; the live queue must not die over this
            logger.LogWarning(ex, "Catch-up of stale person scores failed.");
        }
    }

    /// <summary>
    /// People whose row changed after their last score (or was never scored). Persisting a score does not touch
    /// <c>ModifiedAt</c>, so a calculated person drops out of this set until the next real edit.
    /// </summary>
    public static IQueryable<string> StaleScoreIds(AppDbContext db) => db.People
        .Where(p => p.ModifiedAt != null && (p.ScoreCalculatedAt == null || p.ModifiedAt > p.ScoreCalculatedAt))
        .Select(p => p.Id);

    private async Task CalculateAsync(string personId, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var threat = scope.ServiceProvider.GetRequiredService<IThreatScoreService>();
            await threat.NewCalculatePersonScoreAsync(personId, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Person score for {PersonId} failed.", personId);
        }
    }
}
