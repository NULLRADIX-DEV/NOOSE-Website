using NOOSE_Website.Services.Errors;

namespace NOOSE_Website.Infrastructure.Errors;

/// <summary>Writes the counted errors about once a minute, purges hourly.</summary>
public sealed class ErrorFlushWorker(IServiceScopeFactory scopeFactory, ILogger<ErrorFlushWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan PurgeEvery = TimeSpan.FromHours(1);

    private DateTime _lastPurge = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            /* ignore */
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        // keep the last minute
        await RunOnceAsync(cancellationToken, purge: false);
    }

    internal async Task RunOnceAsync(CancellationToken ct, bool purge = true)
    {
        // no feedback loop
        using var pause = ErrorCollector.Pause();
        try
        {
            using var scope = scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IErrorStore>();
            await store.FlushAsync(ct);
            if (purge && DateTime.UtcNow - _lastPurge >= PurgeEvery)
            {
                _lastPurge = DateTime.UtcNow;
                var removed = await store.PurgeAsync(DateTime.UtcNow, ct);
                if (removed > 0)
                {
                    logger.LogInformation("Error overview: {Count} expired rows deleted.", removed);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            /* ignore */
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error overview write failed.");
        }
    }
}
