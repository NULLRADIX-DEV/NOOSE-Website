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
