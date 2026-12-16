using System.Net.Http;
using System.Net.Http.Json;

namespace NOOSE_Website.Infrastructure.Discord;

/// <summary>Sends queued webhook posts one at a time, so the order per channel holds.</summary>
public sealed class DiscordWebhookWorker(
    IDiscordWebhookQueue queue,
    IHttpClientFactory httpFactory,
    ILogger<DiscordWebhookWorker> logger) : BackgroundService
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

    /// <summary>One post; a failure is logged without the url and never ends the worker.</summary>
    private async Task RunAsync(DiscordWebhookJob job, CancellationToken stoppingToken)
    {
        try
        {
            var client = httpFactory.CreateClient("discord");
            using var response = await client.PostAsJsonAsync(job.Url, job.Payload, stoppingToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Discord webhook returned {Status}.", (int)response.StatusCode);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            /* ignore */
        }
        catch (Exception ex)
        {
            // the message can carry the url, so log the type only
            logger.LogWarning("Discord webhook post failed: {Error}.", ex.GetType().Name);
        }
    }
}
