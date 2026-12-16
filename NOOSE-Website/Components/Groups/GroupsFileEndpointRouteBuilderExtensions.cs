using Microsoft.AspNetCore.Mvc;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Groups;

/// <summary>Protected person-group photo endpoints; classified only for the record's audience.</summary>
public static class GroupsFileEndpointRouteBuilderExtensions
{
    public static IEndpointConventionBuilder MapNooseGroupsFileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/dateien/personengruppen");

        group.MapGet("/foto/{photoId}", async (
            string photoId,
            [FromServices] IPersonGroupService groupService,
            [FromServices] IPersonGroupPhotoStorageService storage,
            [FromServices] IImageVariantService variants,
            [FromServices] IAccessLogService access,
            HttpContext http,
            CancellationToken cancellationToken) =>
        {
            var photo = await groupService.GetPhotoWithGroupAsync(photoId, ViewerScope.From(http.User), cancellationToken);
            // not found / not visible to viewer (partner-gated in the service)
            if (photo?.PersonGroup is null)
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

            await access.LogViewAsync(nameof(PersonGroupPhoto), photoId, cancellationToken);

            return await ProtectedImageResult.CreateAsync(
                http, stream, photo.ContentType, photo.FileNameSaved,
                variants, ImageKinds.Groups, () => storage.OpenRead(photo.FileNameSaved), cancellationToken);
        })
        .RequireAuthorization(Policies.ActiveAgent);

        return group;
    }
}
