using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services;

/// <summary>Address of a photo in the full view: its kind and id.</summary>
public static class PhotoMarkKeys
{
    public static string Of(PersonPhoto photo) => $"{nameof(PersonPhoto)}/{photo.Id}";

    /// <summary>Kind and id; null for anything else.</summary>
    public static (string Kind, string Id)? Read(string? key)
        => key?.Split('/') is [{ Length: > 0 } kind, { Length: > 0 } id] ? (kind, id) : null;
}

/// <inheritdoc cref="IPhotoMarkService" />
public sealed class PhotoMarkService(IDbContextFactory<AppDbContext> dbFactory) : IPhotoMarkService
{
    public async Task<string?> SaveAsync(string photo, string? stamp, double ratio, IReadOnlyList<PhotoMarkInput> marks,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // the full view reaches every circuit
        if (!actor.IsInternalAgent())
        {
            throw new UnauthorizedAccessException("Fotos markieren nur interne Agenten.");
        }
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await FindAsync(db, photo, actor, cancellationToken)
            ?? throw new InvalidOperationException("Dieses Foto gibt es nicht mehr.");
        if (PhotoMarkSet.Stamp(row.PhotoMarks) != stamp)
        {
            throw new InvalidOperationException("Die Markierungen wurden inzwischen geändert. Schließ das Bild und öffne es neu.");
        }

        // tracked for history
        row.PhotoMarks = PhotoMarkRules.Apply(PhotoMarkSet.Parse(row.PhotoMarks), marks, ratio, actor.GetAgentId(), DateTime.UtcNow).Stored();
        await db.SaveChangesAsync(cancellationToken);
        return row.PhotoMarks;
    }

    // one arm per gallery
    private static async Task<IMarkedPhoto?> FindAsync(AppDbContext db, string key, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (PhotoMarkKeys.Read(key) is not (nameof(PersonPhoto), var id))
        {
            return null;
        }
        var photo = await db.PersonPhotos.Include(p => p.Person).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (photo?.Person is not { } person)
        {
            return null;
        }
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);
        return photo;
    }
}
