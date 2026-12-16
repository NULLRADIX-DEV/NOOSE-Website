using Microsoft.Net.Http.Headers;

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
