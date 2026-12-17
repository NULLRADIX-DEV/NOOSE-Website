namespace NOOSE_Website.Services.Images;

/// <summary>Builds both preview widths for each freshly saved photo.</summary>
public sealed class ImagePreviewWorker(ImagePreviewQueue queue, IImageVariantService variants, ILogger<ImagePreviewWorker> logger) : BackgroundService
{
    private static readonly int[] Widths = [ImageVariants.Thumb, ImageVariants.Medium];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await ProcessNextAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            /* ignore */
        }
    }

    /// <summary>Takes one queued job and builds its previews; any failure is logged.</summary>
    public async Task ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        if (!queue.Reader.TryRead(out var job))
        {
            return;
        }

        try
        {
            foreach (var width in Widths)
            {
                await variants.GetAsync(job.Kind, job.FileName, job.Open, job.ContentType, width, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning("Preview build failed: {Kind} {File} {Error}", job.Kind, job.FileName, ex.GetType().Name);
        }
    }
}
