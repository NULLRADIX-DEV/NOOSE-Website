using Microsoft.Net.Http.Headers;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Infrastructure.Storage;

/// <summary>Builds the file result for a protected image: revalidated on every request, never cached by lifetime.</summary>
public static class ProtectedImageResult
{
    /// <summary>Call only after the rights check, the open and the access log line.</summary>
    public static IResult Create(HttpContext http, Stream content, string contentType, string fileNameSaved, int? width = null)
    {
        http.Response.Headers.CacheControl = "private, no-cache";
        http.Response.Headers.XContentTypeOptions = "nosniff";

        var tag = width is { } w ? $"\"{fileNameSaved}-w{w}\"" : $"\"{fileNameSaved}\"";
        var file = Results.File(content, contentType, entityTag: new EntityTagHeaderValue(tag), enableRangeProcessing: true);
        return new DisposingResult(file, content);
    }

    /// <summary>Serves the preview when <c>?w=</c> names a known width, else the original.</summary>
    public static async Task<IResult> CreateAsync(
        HttpContext http, Stream original, string contentType, string fileNameSaved,
        IImageVariantService variants, string kind, Func<Stream> openOriginal, CancellationToken cancellationToken)
    {
        if (ImageVariants.Parse(http.Request.Query["w"].ToString()) is not { } width)
        {
            return Create(http, original, contentType, fileNameSaved);
        }

        try
        {
            if (await variants.GetAsync(kind, fileNameSaved, openOriginal, contentType, width, cancellationToken) is { } variant)
            {
                var stream = File.OpenRead(variant.Path);
                await original.DisposeAsync();
                return Create(http, stream, variant.ContentType, fileNameSaved, width);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            http.RequestServices.GetService<ILoggerFactory>()?.CreateLogger(nameof(ProtectedImageResult))
                .LogWarning(ex, "Preview not readable, serving the original: {File}", fileNameSaved);
        }
        catch
        {
            await original.DisposeAsync();
            throw;
        }

        return Create(http, original, contentType, fileNameSaved);
    }

    private sealed class DisposingResult(IResult inner, Stream content) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            try
            {
                await inner.ExecuteAsync(httpContext);
            }
            finally
            {
                await content.DisposeAsync();
            }
        }
    }
}
