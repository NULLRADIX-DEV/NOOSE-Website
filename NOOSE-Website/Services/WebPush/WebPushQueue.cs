using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace NOOSE_Website.Services.WebPush;

/// <summary>Process-wide hand-off from write paths to the push worker; adding never blocks and never sends.</summary>
public interface IWebPushQueue
{
    /// <summary>Whether the keys are set; without them nothing is queued.</summary>
    bool Configured { get; }

    /// <summary>Queue one push; open ones are lost on a restart.</summary>
    void Enqueue(WebPushJob job);

    ChannelReader<WebPushJob> Reader { get; }
}

/// <inheritdoc cref="IWebPushQueue" />
public sealed class WebPushQueue(IOptions<WebPushOptions> options) : IWebPushQueue
{
    private readonly Channel<WebPushJob> _channel =
        Channel.CreateUnbounded<WebPushJob>(new UnboundedChannelOptions { SingleReader = true });

    public bool Configured => options.Value.IsConfigured;

    public ChannelReader<WebPushJob> Reader => _channel.Reader;

    public void Enqueue(WebPushJob job)
    {
        if (Configured)
        {
            // unbounded, never full
            _channel.Writer.TryWrite(job);
        }
    }
}
