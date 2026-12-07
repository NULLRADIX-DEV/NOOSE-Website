namespace NOOSE_Website.Services.WebPush;

/// <summary>Works off the push queue one job at a time.</summary>
public sealed class WebPushWorker(
    IWebPushQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<WebPushWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
            {
                await RunAsync(job, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            /* ignore */
        }
    }

    /// <summary>One job in its own scope; a failure is logged and never ends the worker.</summary>
    private async Task RunAsync(WebPushJob job, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var pushes = scope.ServiceProvider.GetRequiredService<IWebPushService>();
            await pushes.DeliverAsync(job, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            /* ignore */
        }
        catch (Exception ex)
        {
            // agent id only
            logger.LogError("Push job for agent {AgentId} failed ({Error}).", job.AgentId, ex.GetType().Name);
        }
    }
}
