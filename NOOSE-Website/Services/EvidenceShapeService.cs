using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Services;

/// <summary>The shapes of all items on the shelves of the evidence room, in one answer.</summary>
public interface IEvidenceShapeService
{
    /// <summary>Shapes of the items the list returns; items without a usable picture are left out.</summary>
    Task<ShapeSheet> GetSheetAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class EvidenceShapeService(
    IDbContextFactory<AppDbContext> dbFactory,
    IEvidenceImageStorageService storage,
    IImageShapeService shapes) : IEvidenceShapeService
{
    public async Task<ShapeSheet> GetSheetAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireEvidenceRoomRead(actor);
        List<ShapeSource> sources;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            sources = await db.EvidenceItems.AsNoTracking()
                .Where(i => i.ImageFileName != null && i.ImageFileName != "" && i.ImageContentType != null)
                .Select(i => new ShapeSource(i.Id, i.ImageFileName!, i.ImageContentType!, i.Name))
                .ToListAsync(cancellationToken);
        }
        return await shapes.GetSheetAsync(sources, storage.OpenRead, cancellationToken);
    }
}
