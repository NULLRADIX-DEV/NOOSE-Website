using Microsoft.Extensions.Options;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <inheritdoc />
public class EvidenceImageStorageService : IEvidenceImageStorageService
{
    private readonly FileUploadOptions _options;
    private readonly string _basePath;
    private readonly IImageVariantService _variants;
    private readonly IImagePreviewQueue? _previews;

    public EvidenceImageStorageService(IWebHostEnvironment env, IOptions<FileUploadOptions> options, IImageVariantService variants, IImagePreviewQueue? previews = null)
    {
        _options = options.Value;
        _variants = variants;
        _previews = previews;
        _basePath = Path.IsPathRooted(_options.AsservatePath)
            ? _options.AsservatePath
            : Path.Combine(env.ContentRootPath, _options.AsservatePath);
    }

    public long MaxBytes => _options.MaxBytes;

    public bool IsAllowedType(string contentType)
        => _options.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase);

    public async Task<string> SaveAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_basePath);
        var fileName = $"{Guid.NewGuid():N}{ExtensionFor(contentType)}";
        var target = Path.Combine(_basePath, fileName);

        await using (var fs = File.Create(target))
        {
            await content.CopyToAsync(fs, cancellationToken);
        }

        _previews?.Enqueue(new(ImageKinds.Evidence, fileName, contentType, () => OpenRead(fileName)));
        return fileName;
    }

    public Stream OpenRead(string fileNameSaved)
        => File.OpenRead(SafePath(fileNameSaved));

    public void Delete(string fileNameSaved)
    {
        var path = SafePath(fileNameSaved);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        _variants.DeleteVariants(ImageKinds.Evidence, fileNameSaved);
    }

    private string SafePath(string fileName) => FilePathHelper.SafePath(_basePath, fileName);

    private static string ExtensionFor(string contentType) => contentType.ToLowerInvariant() switch
    {
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "image/webp" => ".webp",
        "image/gif" => ".gif",
        _ => ".bin",
    };
}
