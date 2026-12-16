using System.Threading.Channels;

namespace NOOSE_Website.Infrastructure.Discord;

/// <summary>One webhook post; the url is the secret.</summary>
public sealed record DiscordWebhookJob(string Url, object Payload)
{
    public override string ToString() => nameof(DiscordWebhookJob);
}

/// <summary>Hand-off from push methods to the webhook worker.</summary>
public interface IDiscordWebhookQueue
{
    /// <summary>Queue one post; open ones are lost on a restart.</summary>
    void Enqueue(DiscordWebhookJob job);

    ChannelReader<DiscordWebhookJob> Reader { get; }
}

/// <inheritdoc cref="IDiscordWebhookQueue" />
public sealed class DiscordWebhookQueue : IDiscordWebhookQueue
{
    private readonly Channel<DiscordWebhookJob> _channel =
        Channel.CreateUnbounded<DiscordWebhookJob>(new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<DiscordWebhookJob> Reader => _channel.Reader;

    // unbounded, never full
    public void Enqueue(DiscordWebhookJob job) => _channel.Writer.TryWrite(job);
}
