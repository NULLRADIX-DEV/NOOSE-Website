using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ILibraryService" />
public class LibraryService(
    IDbContextFactory<AppDbContext> dbFactory,
    ILibraryStorageService storage,
    ISapGrantService sapGrants) : ILibraryService
{
    public async Task<List<LibraryFile>> GetListAsync(DocumentViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.LibraryFiles
            .OnlyVisible(db, scope)
            .OrderByDescending(d => d.ModifiedAt ?? d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<LibraryFile> UploadAsync(string title, string? category, DocumentClassification classification,
        Stream content, string originalName, string contentType, long sizeBytes,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireMayAssignClassification(actor, classification);

        title = title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidOperationException("Bitte einen Titel angeben.");
        }
        if (!storage.IsAllowedType(contentType))
        {
            throw new InvalidOperationException("Dieser Dateityp ist nicht erlaubt (PDF, Bilder, Office-Dokumente, Text, ZIP).");
        }
        if (sizeBytes > storage.MaxBytes)
        {
            throw new InvalidOperationException($"Die Datei ist zu groß (max. {storage.MaxBytes / (1024 * 1024)} MB).");
        }

        var file = new LibraryFile
        {
            Title = title,
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            OriginalName = originalName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            SecrecyLevel = classification,
        };

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.LibraryFiles.Add(file);
        await sapGrants.SetInSaveAsync(db, nameof(LibraryFile), file.Id, file.SecrecyLevel, sapAgentIds, actor, cancellationToken);
        // refusals come first
        file.FileNameSaved = await storage.SaveAsync(content, originalName, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return file;
    }

    public async Task RefreshAsync(string id, string title, string? category, DocumentClassification classification,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, string? secrecyReason = null,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        title = title.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidOperationException("Bitte einen Titel angeben.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var file = await db.LibraryFiles.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Datei nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(LibraryFile), file.Id, file.SecrecyLevel, cancellationToken);
        Permission.RequireMayAssignClassification(actor, file.SecrecyLevel, classification);

        file.Title = title;
        file.Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        CriticalChange.NoteSecrecy(db, nameof(LibraryFile), id, file.SecrecyLevel, classification, secrecyReason, actor);
        file.SecrecyLevel = classification;
        await sapGrants.SetInSaveAsync(db, nameof(LibraryFile), id, classification, sapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var file = await db.LibraryFiles.FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Datei nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(LibraryFile), file.Id, file.SecrecyLevel, cancellationToken);

        // soft-delete; physical file kept so DB restore stays possible
        db.LibraryFiles.Remove(file);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<LibraryFile?> GetForDownloadAsync(string id, DocumentViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // missing or hidden: null
        return await db.LibraryFiles.OnlyVisible(db, scope).FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }
}
