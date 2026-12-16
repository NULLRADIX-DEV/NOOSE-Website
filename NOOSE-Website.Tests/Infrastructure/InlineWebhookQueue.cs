using System.Net.Http.Json;
using NOOSE_Website.Infrastructure.Discord;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Posts each queued webhook job at once, so a test sees it in the handler.</summary>
public sealed class InlineWebhookQueue(IHttpClientFactory factory) : IDiscordWebhookQueue
{
    public System.Threading.Channels.ChannelReader<DiscordWebhookJob> Reader =>
        throw new NotSupportedException();

    public void Enqueue(DiscordWebhookJob job)
        => Task.Run(async () =>
        {
            using var response = await factory.CreateClient("discord").PostAsJsonAsync(job.Url, job.Payload);
        }).GetAwaiter().GetResult();
}
