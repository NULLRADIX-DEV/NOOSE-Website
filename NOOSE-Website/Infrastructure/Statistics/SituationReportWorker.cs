using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Infrastructure.Statistics;

/// <summary>Nightly worker that generates the previous month's situation report if it does not yet exist (idempotent).</summary>
public sealed class SituationReportWorker(IServiceScopeFactory scopeFactory, ILogger<SituationReportWorker> logger)
    : BackgroundService
{
    /// <summary>Berlin time of day the check is due.</summary>
    public static readonly TimeSpan RunAt = new(3, 40, 0);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => DailyJobRunner.RunLoopAsync(nameof(SituationReportWorker), TimeSpan.FromSeconds(90), RunAt,
            runWithoutStamp: false, scopeFactory, CheckAsync, logger, stoppingToken);

    private async Task CheckAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (await services.GetRequiredService<ISituationReportService>().GenerateDueAsync(DateTime.UtcNow, cancellationToken))
        {
            logger.LogInformation("Automatischer Monats-Lagebericht für den abgeschlossenen Vormonat erzeugt.");
        }
    }
}
