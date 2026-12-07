using System.Threading.Channels;
using NOOSE_Website.Services.WebPush;

namespace NOOSE_Website.Tests;

/// <summary>A configured push queue that keeps what it was handed.</summary>
public sealed class RecordingPushQueue(bool configured = true) : IWebPushQueue
{
    public List<WebPushJob> Jobs { get; } = [];

    public bool Configured => configured;

    public ChannelReader<WebPushJob> Reader => throw new NotSupportedException();

    public void Enqueue(WebPushJob job)
    {
        if (configured)
        {
            Jobs.Add(job);
        }
    }
}
