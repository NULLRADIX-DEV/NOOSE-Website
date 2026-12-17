using System.Threading.Channels;

namespace NOOSE_Website.Services.Images;

/// <summary>One saved photo whose previews are due.</summary>
public sealed record ImagePreviewJob(string Kind, string FileName, string ContentType, Func<Stream> Open);

/// <summary>Hands saved photos to the preview worker without waiting for it.</summary>
public interface IImagePreviewQueue
{
    /// <summary>Queues a job; false when the queue is full and the preview waits for the first fetch.</summary>
    bool Enqueue(ImagePreviewJob job);
}

/// <inheritdoc />
public sealed class ImagePreviewQueue : IImagePreviewQueue
{
    private const int Capacity = 64;

    private readonly Channel<ImagePreviewJob> _channel = Channel.CreateBounded<ImagePreviewJob>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public ChannelReader<ImagePreviewJob> Reader => _channel.Reader;

    public bool Enqueue(ImagePreviewJob job) => _channel.Writer.TryWrite(job);
}
