using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Nightly background sweep; recalculates threat scores.</summary>
public sealed class ThreatScoreSweepWorker(IServiceScopeFactory scopeFactory, ILogger<ThreatScoreSweepWorker> logger)
    : BackgroundService
{
    /// <summary>Berlin time of day the sweep is due.</summary>
    public static readonly TimeSpan RunAt = new(3, 10, 0);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        // first-start seed
        => DailyJobRunner.RunLoopAsync(nameof(ThreatScoreSweepWorker), TimeSpan.FromSeconds(60), RunAt,
            runWithoutStamp: true, scopeFactory, SweepAsync, logger, stoppingToken);

    private async Task SweepAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var service = services.GetRequiredService<IThreatScoreService>();
        var factions = await service.NewCalculateAllAsync(cancellationToken);
        var people = await service.NewCalculateAllPeopleScoresAsync(cancellationToken);
        logger.LogInformation("Threat sweep: {Fraktionen} factions + {Personen} people recalculated.",
            factions, people);
    }
}
