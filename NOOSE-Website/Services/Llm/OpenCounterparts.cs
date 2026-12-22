using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Data.Entities.Warrants;

namespace NOOSE_Website.Services;

/// <summary>What the records at the other end are called for one viewer; one that viewer may not open is missing.</summary>
/// <remarks>FIBI neither names nor counts a hidden record, so a caller drops the line of a missing key and counts what is left.</remarks>
internal static class OpenCounterparts
{
    /// <summary>Known types <see cref="RecordsReference"/> has no name for; the line stays, without one.</summary>
    private static readonly string[] Nameless = [nameof(Law), nameof(PersonDoc), nameof(Observation), nameof(Warrant)];

    /// <summary>Name by reference; null for an open target this resolver cannot name.</summary>
    public static async Task<Dictionary<(string Type, string Id), string?>> ResolveAsync(AppDbContext db,
        IEnumerable<(string Type, string Id)> refs, ViewerScope view, CancellationToken cancellationToken = default)
    {
        var all = refs.Distinct().ToList();
        var names = new Dictionary<(string Type, string Id), string?>();
        if (all.Count == 0)
        {
            return names;
        }
        var resolved = await RecordsReference.ResolveAsync(db, all, cancellationToken,
            mayAllTaskforces: view.MayAllTaskforces, meId: view.MeId, viewer: view);
        foreach (var key in all)
        {
            if (resolved.TryGetValue(key, out var hit) && !(hit.IsCovert && !view.MayClassifiedRead))
            {
                names[key] = hit.Display;
            }
        }

        // groups and invites decide
        foreach (var (id, title) in await PresentationVisibility.VisibleTitlesAsync(db,
            all.Where(r => r.Type == nameof(Presentation)).Select(r => r.Id).ToList(), view, cancellationToken))
        {
            names[(nameof(Presentation), id)] = title;
        }

        var nameless = all.Where(r => Nameless.Contains(r.Type)).ToList();
        var hidden = await RecordVisibility.HiddenRefsAsync(db, nameless, view, cancellationToken);
        foreach (var key in nameless.Where(r => !hidden.Contains(r)))
        {
            names[key] = null;
        }

        // a shared brief has no reader to check
        if (view.MeId is null && !view.Clearance.SeesAll)
        {
            var documents = names.Keys.Where(k => k.Type == nameof(Document)).Select(k => k.Id).ToList();
            var revoked = documents.Count == 0 ? [] : await db.DocumentAccessExclusions.AsNoTracking()
                .Where(x => documents.Contains(x.DocumentId)).Select(x => x.DocumentId).Distinct().ToListAsync(cancellationToken);
            foreach (var id in revoked)
            {
                names.Remove((nameof(Document), id));
            }
        }
        NamedRecords.Note(names.Keys);
        return names;
    }
}
