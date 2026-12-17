using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <summary>Shared body of a record gallery store: files outside wwwroot, server-assigned names, bare-name reads only.</summary>
public abstract class RecordPhotoStorageService
{
    private readonly FileUploadOptions _options;
    private readonly string _basePath;
    private readonly string _kind;
    private readonly IImageVariantService _variants;
    private readonly IImagePreviewQueue? _previews;

    protected RecordPhotoStorageService(IWebHostEnvironment env, FileUploadOptions options, string relativeOrRootedPath, string kind, IImageVariantService variants, IImagePreviewQueue? previews = null)
    {
        _options = options;
        _kind = kind;
        _variants = variants;
        _previews = previews;
        _basePath = Path.IsPathRooted(relativeOrRootedPath)
            ? relativeOrRootedPath
            : Path.Combine(env.ContentRootPath, relativeOrRootedPath);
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

        _previews?.Enqueue(new(_kind, fileName, contentType, () => OpenRead(fileName)));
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
        _variants.DeleteVariants(_kind, fileNameSaved);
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
