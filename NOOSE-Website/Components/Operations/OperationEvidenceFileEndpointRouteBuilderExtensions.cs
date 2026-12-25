using Microsoft.AspNetCore.Mvc;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Operations;

/// <summary>Pictures of evidence protocols, for whoever may read the operation; never for partners.</summary>
public static class OperationEvidenceFileEndpointRouteBuilderExtensions
{
    public static IEndpointConventionBuilder MapNooseOperationEvidenceFileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/dateien/operationen");

        group.MapGet("/beweis/{photoId}", async (
            string photoId,
            [FromServices] IOperationEvidenceService evidence,
            [FromServices] IOperationEvidencePhotoStorageService storage,
            [FromServices] IImageVariantService variants,
            [FromServices] IAccessLogService access,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var photo = await evidence.GetPhotoAsync(photoId, http.User, cancellationToken);
            if (photo is null)
            {
                return Results.NotFound();
            }

            Stream stream;
            try
            {
                stream = storage.OpenRead(photo.FileNameSaved);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return Results.NotFound();
            }

            await access.LogViewAsync(nameof(OperationEvidencePhoto), photoId, cancellationToken);
            return await ProtectedImageResult.CreateAsync(
                http, stream, photo.ContentType, photo.FileNameSaved,
                variants, ImageKinds.OperationEvidence, () => storage.OpenRead(photo.FileNameSaved), cancellationToken);
        })
        .RequireAuthorization(Policies.ActiveAgent);

        return group;
    }
}
