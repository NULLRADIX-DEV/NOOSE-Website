using System.Diagnostics.CodeAnalysis;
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
    /// <summary>Queue one post; urgent ones leave first, open ones are lost on a restart.</summary>
    void Enqueue(DiscordWebhookJob job, bool urgent = false);

    /// <summary>Next post, urgent first; waits until one arrives.</summary>
    ValueTask<DiscordWebhookJob> DequeueAsync(CancellationToken cancellationToken);

    /// <summary>Next post if one is waiting, urgent first.</summary>
    bool TryDequeue([MaybeNullWhen(false)] out DiscordWebhookJob job);
}

/// <inheritdoc cref="IDiscordWebhookQueue" />
public sealed class DiscordWebhookQueue : IDiscordWebhookQueue
{
    private readonly Channel<DiscordWebhookJob> _normal =
        Channel.CreateUnbounded<DiscordWebhookJob>(new UnboundedChannelOptions { SingleReader = true });

    private readonly Channel<DiscordWebhookJob> _urgent =
        Channel.CreateUnbounded<DiscordWebhookJob>(new UnboundedChannelOptions { SingleReader = true });

    // unbounded, never full
    public void Enqueue(DiscordWebhookJob job, bool urgent = false)
        => (urgent ? _urgent : _normal).Writer.TryWrite(job);

    public bool TryDequeue([MaybeNullWhen(false)] out DiscordWebhookJob job)
        => _urgent.Reader.TryRead(out job) || _normal.Reader.TryRead(out job);

    public async ValueTask<DiscordWebhookJob> DequeueAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (TryDequeue(out var job))
            {
                return job;
            }
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var urgent = _urgent.Reader.WaitToReadAsync(stop.Token).AsTask();
            var normal = _normal.Reader.WaitToReadAsync(stop.Token).AsTask();
            try
            {
                await Task.WhenAny(urgent, normal);
            }
            finally
            {
                // release the losing wait
                await stop.CancelAsync();
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
