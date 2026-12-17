using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Gamification;

/// <summary>Nightly background sweep; awards newly-earned milestone badges to agents.</summary>
public sealed class GamificationSweepWorker(IServiceScopeFactory scopeFactory, ILogger<GamificationSweepWorker> logger)
    : BackgroundService
{
    /// <summary>Berlin time of day the sweep is due.</summary>
    public static readonly TimeSpan RunAt = new(3, 25, 0);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => DailyJobRunner.RunLoopAsync(nameof(GamificationSweepWorker), TimeSpan.FromSeconds(90), RunAt,
            runWithoutStamp: false, scopeFactory, SweepAsync, logger, stoppingToken);

    private async Task SweepAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var awarded = await services.GetRequiredService<IGamificationService>().SweepAsync(cancellationToken);
        if (awarded > 0)
        {
            logger.LogInformation("Gamification sweep: {Count} badges awarded.", awarded);
        }
    }
}
