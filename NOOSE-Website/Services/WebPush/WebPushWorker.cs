namespace NOOSE_Website.Services.WebPush;

/// <summary>Works off the push queue, a few jobs at once so one slow push service never holds up an alarm.</summary>
public sealed class WebPushWorker(
    IWebPushQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<WebPushWorker> logger) : BackgroundService
{
    /// <summary>Jobs sent at the same time.</summary>
    public const int Parallelism = 8;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var parallel = new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = stoppingToken };
            await Parallel.ForEachAsync(queue.Reader.ReadAllAsync(stoppingToken), parallel,
                async (job, ct) => await RunAsync(job, ct));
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
