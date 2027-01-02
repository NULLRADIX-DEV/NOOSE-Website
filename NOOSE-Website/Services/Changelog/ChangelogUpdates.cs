using NOOSE_Website.Models.Changelog;

namespace NOOSE_Website.Services.Changelog;

/// <summary>Regroups the releases by the day their lines arrived, one group per update.</summary>
public static class ChangelogUpdates
{
    /// <summary>Updates, newest first; lines newer than the last visit count as unread.</summary>
    public static IReadOnlyList<ChangelogUpdateView> From(
        IReadOnlyList<ChangelogReleaseView> releases, DateTime? lastSeenUtc)
    {
        var lines = releases.SelectMany(r => r.Entries.Select(e => (Release: r, Entry: e))).ToList();
        if (lines.Count == 0)
        {
            return [];
        }

        // the first import carries the whole history
        var import = lines.Min(l => Day(l.Entry));

        var updates = lines
            .GroupBy(l => Day(l.Entry) == import ? l.Release.Id : Day(l.Entry).ToString("yyyy-MM-dd"))
            .Select(g => new ChangelogUpdateView(
                g.Key,
                Day(g.First().Entry) == import ? g.First().Release.Date.Date : Day(g.First().Entry),
                ChangelogNumbers.Latest(g.Select(l => l.Entry.Number ?? l.Release.Version)),
                g.Count(l => lastSeenUtc is { } seen && l.Entry.ArrivedAt > seen),
                g.Select(l => l.Entry).ToList()))
            // stable sort keeps release order
            .OrderByDescending(u => u.Date)
            .ToList();

        // a late line never lowers it
        for (var i = updates.Count - 2; i >= 0; i--)
        {
            updates[i] = updates[i] with { Version = ChangelogNumbers.Latest([updates[i].Version, updates[i + 1].Version]) };
        }
        return updates;
    }

    private static DateTime Day(ChangelogEntryView entry)
        => DateTime.SpecifyKind(entry.ArrivedAt, DateTimeKind.Utc).ToLocalTime().Date;
}
