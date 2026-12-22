using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;

namespace NOOSE_Website.Services;

/// <summary>Read gate of a library document. Three independent layers, all three required.</summary>
/// <remarks>
/// Existed only inside <see cref="DocumentService"/> before, while <see cref="Visibility.IsRecordVisibleAsync"/>
/// applied the first layer alone — so a taskforce-internal document, or one an agent had been explicitly excluded
/// from, stayed reachable through its comments, sources, followups, links, custom fields, requests and the NOOSEI
/// record anchor. This is the one place where the point-check was weaker than the list path.
/// </remarks>
public static class DocumentVisibility
{
    /// <summary>Documents the viewer may see: clearance level, owning taskforce, and per-agent revocation.</summary>
    public static IQueryable<Document> OnlyVisible(this IQueryable<Document> query, AppDbContext db, DocumentViewerScope scope)
    {
        // locals keep parameters
        bool isLeadership = scope.IsLeadership, isAdmin = scope.IsAdmin;
        string? meId = scope.MeId;
        return RecordVisibility.OnlyVisible(query, db, scope.Clearance)
            // taskforce-internal: members and leadership/admin only
            .Where(d => d.OwnerTaskforceId == null
                || isLeadership
                || (meId != null && db.TaskforceAgents.Any(ta => ta.TaskforceId == d.OwnerTaskforceId && ta.AgentId == meId)))
            // per-agent revocation (admins always retain access)
            .Where(d => isAdmin || meId == null
                // explicit: callers may switch filters off
                || !db.DocumentAccessExclusions.Any(x => x.DocumentId == d.Id && x.AgentId == meId && !x.IsDeleted));
    }

    /// <summary>All three layers for a full viewer scope; shadows the generic record gate for documents.</summary>
    public static IQueryable<Document> OnlyVisible(this IQueryable<Document> query, AppDbContext db, ViewerScope scope)
        => query.OnlyVisible(db, scope.AsDocumentScope());

    /// <summary>All three layers for a bare clearance, as a viewer without leadership or admin.</summary>
    public static IQueryable<Document> OnlyVisible(this IQueryable<Document> query, AppDbContext db, ClearanceScope scope)
        => query.OnlyVisible(db, new DocumentViewerScope(scope, IsLeadership: false, IsAdmin: false, scope.MeId));

    /// <summary>Point-check. Missing and invisible are the same answer — the caller must not learn which.</summary>
    public static Task<bool> IsVisibleAsync(
        AppDbContext db, string documentId, DocumentViewerScope scope, CancellationToken cancellationToken = default)
        => db.Documents.OnlyVisible(db, scope).AnyAsync(d => d.Id == documentId, cancellationToken);

    /// <summary>Of a candidate id set, those the viewer may see. Absent = hidden.</summary>
    public static async Task<HashSet<string>> VisibleIdsAsync(
        AppDbContext db, IReadOnlyCollection<string> documentIds, DocumentViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        if (documentIds.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
        var ids = await db.Documents.OnlyVisible(db, scope)
            .Where(d => documentIds.Contains(d.Id))
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet(StringComparer.Ordinal);
    }
}
