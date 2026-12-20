using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;

namespace NOOSE_Website.Services;

/// <summary>Library file visibility: the clearance level and nothing else. Partners have no library at all.</summary>
public static class LibraryVisibility
{
    /// <summary>Files the viewer may see, by the same rule as every other classified record.</summary>
    public static IQueryable<LibraryFile> OnlyVisible(this IQueryable<LibraryFile> query, AppDbContext db, DocumentViewerScope scope)
        => RecordVisibility.OnlyVisible(query, db, scope.Clearance);
}
