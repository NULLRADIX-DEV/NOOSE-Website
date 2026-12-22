using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Public;

namespace NOOSE_Website.Services.Public;

/// <summary>Whether a notice may still be called by its name: only while the reader may see its file.</summary>
/// <remarks>The notice keeps its own copy of the name, and tips, objections and press releases point at it for years.</remarks>
public static class PublicNoticeNames
{
    /// <summary>What a citizen reads in place of the name.</summary>
    public const string ForCitizen = "eine nicht mehr öffentliche Ausschreibung";

    /// <summary>What the desk reads in place of the name.</summary>
    public const string ForDesk = "Eingestufte Akte";

    /// <summary>Outside the house: open files only.</summary>
    public static ClearanceScope Outside => default;

    /// <summary>Of these notices, the ones whose person or faction file this reader may not see; the trash included.</summary>
    public static async Task<HashSet<string>> ClosedAsync(AppDbContext db, IEnumerable<string?> noticeIds, ClearanceScope reader,
        CancellationToken cancellationToken = default)
    {
        var ids = noticeIds.OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0 || reader.SeesAll)
        {
            return [];
        }
        return (await Closed(db, reader).Where(f => ids.Contains(f.Id)).Select(f => f.Id).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>File numbers of every notice about a file this reader may not see, for texts that quote one.</summary>
    public static async Task<List<string>> ClosedNumbersAsync(AppDbContext db, ClearanceScope reader,
        CancellationToken cancellationToken = default)
        => reader.SeesAll
            ? []
            : await Closed(db, reader).Where(f => f.CaseNumber != null).Select(f => f.CaseNumber!).ToListAsync(cancellationToken);

    /// <summary>True if one of these texts quotes one of these numbers.</summary>
    public static bool Quotes(IReadOnlyList<string> numbers, params string?[] texts)
        => numbers.Any(n => texts.Any(t => t is not null && t.Contains(n, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Of these press releases, the ones whose draft or published text quotes a notice closed to the reader.</summary>
    /// <remarks>Titles and teasers decide first; a body is loaded only for a release they leave open, and only when it
    /// carries some notice number.</remarks>
    public static async Task<HashSet<string>> ClosedReleasesAsync(AppDbContext db, IReadOnlyCollection<string> releaseIds,
        ClearanceScope reader, CancellationToken cancellationToken = default)
    {
        if (releaseIds.Count == 0 || await ClosedNumbersAsync(db, reader, cancellationToken) is not { Count: > 0 } numbers)
        {
            return [];
        }
        var ids = releaseIds.ToList();
        var heads = await db.Pressemitteilungen.IgnoreQueryFilters().AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Title, m.Teaser, m.ContentTitle, m.ContentTeaser })
            .ToListAsync(cancellationToken);
        var closed = heads.Where(m => Quotes(numbers, m.Title, m.Teaser, m.ContentTitle, m.ContentTeaser))
            .Select(m => m.Id)
            .ToHashSet(StringComparer.Ordinal);
        var undecided = heads.Select(m => m.Id).Where(id => !closed.Contains(id)).ToList();
        if (undecided.Count > 0)
        {
            var bodies = await QuotingInTheBody(db, undecided)
                .Select(m => new { m.Id, m.DraftHtml, m.ContentHtml })
                .ToListAsync(cancellationToken);
            closed.UnionWith(bodies.Where(m => Quotes(numbers, m.DraftHtml, m.ContentHtml)).Select(m => m.Id));
        }
        return closed;
    }

    /// <summary>Of these releases, trash included, the ones with some notice number in a body.</summary>
    internal static IQueryable<Pressemitteilung> QuotingInTheBody(AppDbContext db, List<string> ids)
    {
        const string marker = PublicWantedService.CaseNumberPrefix + "-";
        return db.Pressemitteilungen.IgnoreQueryFilters().AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Where(m => (m.DraftHtml != null && m.DraftHtml.Contains(marker))
                || (m.ContentHtml != null && m.ContentHtml.Contains(marker)));
    }

    /// <summary>Notices about a file this reader may not see; the lifted filter covers the whole statement.</summary>
    internal static IQueryable<OeffentlicheFahndung> Closed(AppDbContext db, ClearanceScope reader)
    {
        var people = db.People.OnlyVisible(db, reader).Select(p => p.Id);
        var factions = db.Factions.OnlyVisible(db, reader).Select(f => f.Id);
        return db.OeffentlicheFahndungen.IgnoreQueryFilters().AsNoTracking()
            .Where(f => (f.PersonId != null && db.People.Any(p => p.Id == f.PersonId) && !people.Contains(f.PersonId))
                || (f.FactionId != null && db.Factions.Any(x => x.Id == f.FactionId) && !factions.Contains(f.FactionId)));
    }
}
