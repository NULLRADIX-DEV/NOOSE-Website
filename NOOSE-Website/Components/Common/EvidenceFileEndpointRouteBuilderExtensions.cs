using System.IO.Compression;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common;

/// <summary>Protected evidence-item images, and the shapes of all of them for the shelves of the room.</summary>
public static class EvidenceFileEndpointRouteBuilderExtensions
{
    public static IEndpointConventionBuilder MapNooseEvidenceFileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/dateien/asservate");

        group.MapGet("/{itemId}", async (
            string itemId,
            [FromServices] IEvidenceService evidence,
            [FromServices] IEvidenceImageStorageService storage,
            [FromServices] IImageVariantService variants,
            [FromServices] IAccessLogService access,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var item = await evidence.GetItemAsync(itemId, cancellationToken);
            if (item is null || string.IsNullOrEmpty(item.ImageFileName))
            {
                return Results.NotFound();
            }

            Stream stream;
            try
            {
                stream = storage.OpenRead(item.ImageFileName);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return Results.NotFound();
            }

            await access.LogViewAsync(nameof(EvidenceItem), itemId, cancellationToken);

            return await ProtectedImageResult.CreateAsync(
                http, stream, item.ImageContentType ?? "application/octet-stream", item.ImageFileName,
                variants, ImageKinds.Evidence, () => storage.OpenRead(item.ImageFileName), cancellationToken);
        })
        .RequireAuthorization(Policies.ActiveAgent);

        // one answer for all shelves
        group.MapGet("/formen", async (
            [FromServices] IEvidenceShapeService shapes,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var sheet = await shapes.GetSheetAsync(http.User, cancellationToken);
            http.Response.Headers.CacheControl = "private, no-cache";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.Vary = "Accept-Encoding";
            var tag = new EntityTagHeaderValue($"\"{sheet.Tag}\"");
            if (http.Request.Headers.AcceptEncoding.ToString().Contains("gzip", StringComparison.OrdinalIgnoreCase))
            {
                http.Response.Headers.ContentEncoding = "gzip";
                return Results.Bytes(sheet.Packed, "application/octet-stream", entityTag: tag);
            }
            return Results.Stream(new GZipStream(new MemoryStream(sheet.Packed), CompressionMode.Decompress), "application/octet-stream", entityTag: tag);
        })
        .RequireAuthorization(Policies.ActiveAgent, Policies.InternalAgent);

        return group;
    }
}
