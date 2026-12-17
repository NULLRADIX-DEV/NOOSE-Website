using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Nightly threat score sweep, after a catch-up of stale scores.</summary>
public sealed class ThreatScoreSweepWorker(IServiceScopeFactory scopeFactory, ILogger<ThreatScoreSweepWorker> logger)
    : BackgroundService
{
    /// <summary>Berlin time of day the sweep is due.</summary>
    public static readonly TimeSpan RunAt = new(3, 10, 0);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await CatchUpAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex) when (stoppingToken.IsCancellationRequested)
        {
            // shutdown noise
            logger.LogWarning(ex, "Threat score catch-up ended by shutdown.");
            return;
        }

        // first-start seed
        await DailyJobRunner.RunLoopAsync(nameof(ThreatScoreSweepWorker), TimeSpan.FromSeconds(60), RunAt,
            runWithoutStamp: true, scopeFactory, SweepAsync, logger, stoppingToken);
    }

    /// <summary>Active people changed after their last score, or never scored.</summary>
    public static IQueryable<string> StaleScoreIds(AppDbContext db) => db.People.OnlyActive()
        .Where(p => p.ModifiedAt != null && (p.ScoreCalculatedAt == null || p.ModifiedAt > p.ScoreCalculatedAt))
        .Select(p => p.Id);

    // boot catch-up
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
            // sweep follows
            logger.LogWarning(ex, "Catch-up of stale person scores failed.");
        }
    }

    private async Task SweepAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var service = services.GetRequiredService<IThreatScoreService>();
        var factions = await service.NewCalculateAllAsync(cancellationToken);
        var people = await service.NewCalculateAllPeopleScoresAsync(cancellationToken);
        logger.LogInformation("Threat sweep: {Fraktionen} factions + {Personen} people recalculated.",
            factions, people);
    }
}
