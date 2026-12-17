using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NSubstitute;
using SkiaSharp;

namespace NOOSE_Website.Tests.Services.Images;

/// <summary>Previews are built right after upload, never in the request.</summary>
public sealed class ImagePreviewWorkerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "noose-preview-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* best effort */ }
    }

    private sealed class FakeQueue : IImagePreviewQueue
    {
        public List<ImagePreviewJob> Jobs { get; } = [];

        public bool Enqueue(ImagePreviewJob job)
        {
            Jobs.Add(job);
            return true;
        }
    }

    private FileStorageService Store(IImagePreviewQueue? queue)
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(_root);
        return new FileStorageService(env, Options.Create(new FileUploadOptions()), Substitute.For<IImageVariantService>(), queue);
    }

    private static byte[] Png(int width = 1000, int height = 800)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(10, 120, 200));
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 90).ToArray();
    }

    private string VariantFile(int width, string file)
        => Path.Combine(_root, "vorschau", ImageKinds.People, width.ToString(), file + ".webp");

    private ImagePreviewWorker Worker(ImagePreviewQueue queue)
        => new(queue, new ImageVariantService(Path.Combine(_root, "vorschau"), NullLogger<ImageVariantService>.Instance), NullLogger<ImagePreviewWorker>.Instance);

    [Fact]
    public async Task Worker_creates_both_sizes_for_a_saved_png()
    {
        var queue = new ImagePreviewQueue();
        var store = Store(queue);
        var name = await store.SaveAsync(new MemoryStream(Png()), "image/png");

        await Worker(queue).ProcessNextAsync();

        Assert.True(File.Exists(VariantFile(ImageVariants.Thumb, name)));
        Assert.True(File.Exists(VariantFile(ImageVariants.Medium, name)));
    }

    [Fact]
    public async Task Save_enqueues_with_kind_and_name()
    {
        var queue = new FakeQueue();
        var bytes = Png();
        var name = await Store(queue).SaveAsync(new MemoryStream(bytes), "image/png");

        var job = Assert.Single(queue.Jobs);
        Assert.Equal(ImageKinds.People, job.Kind);
        Assert.Equal(name, job.FileName);
        Assert.Equal("image/png", job.ContentType);
        using var open = job.Open();
        using var copy = new MemoryStream();
        await open.CopyToAsync(copy);
        Assert.Equal(bytes, copy.ToArray());
    }

    [Fact]
    public void Full_queue_drops_without_throwing()
    {
        var queue = new ImagePreviewQueue();
        var job = new ImagePreviewJob(ImageKinds.People, "a.png", "image/png", () => new MemoryStream());

        for (var i = 0; i < 64; i++)
        {
            Assert.True(queue.Enqueue(job));
        }

        Assert.False(queue.Enqueue(job));
    }

    [Fact]
    public async Task Save_does_not_throw_when_the_queue_is_full()
    {
        var queue = new ImagePreviewQueue();
        var store = Store(queue);
        for (var i = 0; i < 65; i++)
        {
            await store.SaveAsync(new MemoryStream(Png(10, 10)), "image/png");
        }
    }

    [Fact]
    public async Task Preview_of_deleted_photo_is_skipped()
    {
        var queue = new ImagePreviewQueue();
        var store = Store(queue);
        var name = await store.SaveAsync(new MemoryStream(Png()), "image/png");
        store.Delete(name);

        await Worker(queue).ProcessNextAsync();

        Assert.False(File.Exists(VariantFile(ImageVariants.Thumb, name)));
        Assert.False(File.Exists(VariantFile(ImageVariants.Medium, name)));
        Assert.Empty(Directory.Exists(Path.Combine(_root, "vorschau")) ? Directory.GetFiles(Path.Combine(_root, "vorschau"), "*", SearchOption.AllDirectories) : []);
    }

    [Fact]
    public async Task Gif_is_not_resized()
    {
        var queue = new ImagePreviewQueue();
        var gif = new ImagePreviewJob(ImageKinds.People, "a.gif", "image/gif", () => new MemoryStream(Png()));
        queue.Enqueue(gif);

        await Worker(queue).ProcessNextAsync();

        Assert.False(File.Exists(VariantFile(ImageVariants.Thumb, "a.gif")));
    }

    [Fact]
    public async Task A_failing_job_does_not_stop_the_next()
    {
        var queue = new ImagePreviewQueue();
        queue.Enqueue(new ImagePreviewJob(ImageKinds.People, "boom.png", "image/png", () => throw new InvalidOperationException("boom")));
        var store = Store(queue);
        var name = await store.SaveAsync(new MemoryStream(Png()), "image/png");
        var worker = Worker(queue);

        await worker.ProcessNextAsync();
        await worker.ProcessNextAsync();

        Assert.True(File.Exists(VariantFile(ImageVariants.Thumb, name)));
    }

    [Fact]
    public async Task A_cancellation_inside_a_job_is_a_job_failure()
    {
        var queue = new ImagePreviewQueue();
        queue.Enqueue(new ImagePreviewJob(ImageKinds.People, "c.png", "image/png", () => throw new OperationCanceledException()));

        await Worker(queue).ProcessNextAsync();
    }

    [Fact]
    public async Task A_cancelled_worker_still_stops()
    {
        var queue = new ImagePreviewQueue();
        queue.Enqueue(new ImagePreviewJob(ImageKinds.People, "c.png", "image/png", () => throw new OperationCanceledException()));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Worker(queue).ProcessNextAsync(cts.Token));
    }
}
