using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using NOOSE_Website.Infrastructure.Discord;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Posts each queued webhook job at once, so a test sees it in the handler.</summary>
public sealed class InlineWebhookQueue(IHttpClientFactory factory) : IDiscordWebhookQueue
{
    public ValueTask<DiscordWebhookJob> DequeueAsync(CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public bool TryDequeue([MaybeNullWhen(false)] out DiscordWebhookJob job)
        => throw new NotSupportedException();

    public void Enqueue(DiscordWebhookJob job, bool urgent = false)
        => PostAsync(job).GetAwaiter().GetResult();

    private async Task PostAsync(DiscordWebhookJob job)
    {
        await Task.Yield();
        using var response = await factory.CreateClient("discord").PostAsJsonAsync(job.Url, job.Payload);
    }
}
