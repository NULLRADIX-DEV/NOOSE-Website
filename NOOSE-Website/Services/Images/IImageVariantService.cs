namespace NOOSE_Website.Services.Images;

/// <summary>A preview file on disk and the content type to serve it with.</summary>
public sealed record ImageVariant(string Path, string ContentType);

/// <summary>Creates, finds and deletes the downscaled copies of stored photos.</summary>
public interface IImageVariantService
{
    /// <summary>Returns the preview, creating it on first use; null means serve the original.</summary>
    Task<ImageVariant?> GetAsync(string kind, string fileNameSaved, Func<Stream> openOriginal, string contentType, int width, CancellationToken cancellationToken = default);

    /// <summary>Removes every width of one photo, deferred while a build runs; file delete failures are logged.</summary>
    Task DeleteVariants(string kind, string fileNameSaved);
}
