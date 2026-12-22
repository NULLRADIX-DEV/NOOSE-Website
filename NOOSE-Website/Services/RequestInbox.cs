using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Requests;

namespace NOOSE_Website.Services;

/// <summary>What a decider sees of the open requests: only those about records their clearance covers.</summary>
public static class RequestInbox
{
    /// <summary>Ids of these requests without the ones about a record the viewer may not see.</summary>
    /// <remarks>A request stores its target's name, so a record raised after the request takes its line along.</remarks>
    public static async Task<List<string>> VisibleIdsAsync(AppDbContext db, IQueryable<Request> open, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var rows = await open.AsNoTracking()
            .Select(r => new { r.Id, r.TargetType, r.TargetId })
            .ToListAsync(cancellationToken);
        var hidden = await RecordVisibility.HiddenRefsAsync(db,
            rows.Select(r => (r.TargetType, r.TargetId)).ToList(), scope, cancellationToken);
        return rows.Where(r => !hidden.Contains((r.TargetType, r.TargetId))).Select(r => r.Id).ToList();
    }
}
