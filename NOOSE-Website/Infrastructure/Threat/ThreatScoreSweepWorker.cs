using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Daily background sweep; recalculates threat scores.</summary>
/// <remarks>
/// It first catches up the scores that went stale while the app was down (queued ones die with the process), and only
/// then waits for the full sweep, so the two never run side by side. The live queue worker can still hit the same
/// person at the same time, as it always could.
/// </remarks>
public sealed class ThreatScoreSweepWorker(
    IServiceScopeFactory scopeFactory, ILogger<ThreatScoreSweepWorker> logger, TimeProvider? timeProvider = null)
    : BackgroundService
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await CatchUpAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(60), _time, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex) when (stoppingToken.IsCancellationRequested)
        {
            // a half-disposed host throws all sorts of things; faulting the service would only be noise on shutdown
            logger.LogWarning(ex, "Threat score catch-up ended by shutdown.");
            return;
        }

        using var timer = new PeriodicTimer(Interval, _time);
        do
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Threat score sweep ended by shutdown.");
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Threat score sweep failed.");
            }
        }
        while (await SafeWaitAsync(timer, stoppingToken));
    }

    /// <summary>
    /// Active people whose row changed after their last score (or was never scored). Persisting a score does not touch
    /// <c>ModifiedAt</c>, so a calculated person leaves this set until the next real edit. Archived files stay as
    /// they are, like in the sweep.
    /// </summary>
    public static IQueryable<string> StaleScoreIds(AppDbContext db) => db.People.OnlyActive()
        .Where(p => p.ModifiedAt != null && (p.ScoreCalculatedAt == null || p.ModifiedAt > p.ScoreCalculatedAt))
        .Select(p => p.Id);

    // without this a page shows an old score as current until the first sweep
    private async Task CatchUpAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            var service = scope.ServiceProvider.GetRequiredService<IThreatScoreService>();
            await using var db = await factory.CreateDbContextAsync(stoppingToken);
            foreach (var id in await StaleScoreIds(db).ToListAsync(stoppingToken))
            {
                try
                {
                    await service.NewCalculatePersonScoreAsync(id, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Catch-up score for {PersonId} failed.", id);
                }
            }
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // the sweep still follows
            logger.LogWarning(ex, "Catch-up of stale person scores failed.");
        }
    }

    private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IThreatScoreService>();
        var factions = await service.NewCalculateAllAsync(cancellationToken);
        var people = await service.NewCalculateAllPeopleScoresAsync(cancellationToken);
        logger.LogInformation("Threat sweep: {Fraktionen} factions + {Personen} people recalculated.",
            factions, people);
    }
}
