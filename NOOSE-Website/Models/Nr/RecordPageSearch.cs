namespace NOOSE_Website.Models.Nr;

/// <summary>The entries a page has loaded for one section.</summary>
public sealed record SectionEntries(SectionLink Section, IReadOnlyList<EntryView> Entries);

/// <summary>"In dieser Akte suchen": filters what is loaded, no queries.</summary>
public static class RecordPageSearch
{
    /// <summary>Sections with hits, in page order; a blank search finds nothing.</summary>
    public static IReadOnlyList<SectionEntries> Find(IReadOnlyList<SectionEntries> sections, string? search)
    {
        var term = Plain(search).Trim();
        if (term.Length == 0)
        {
            return [];
        }

        return sections
            .Select(s => s with { Entries = s.Entries.Where(e => Matches(e, term)).ToList() })
            .Where(s => s.Entries.Count > 0)
            .ToList();
    }

    private static bool Matches(EntryView entry, string term)
        => Plain(string.Join(' ', entry.Title, entry.Meta, entry.Sub, entry.More))
            .Contains(term, StringComparison.OrdinalIgnoreCase);

    // dates hold day and month together
    private static string Plain(string? text) => (text ?? string.Empty).Replace('\u00a0', ' ');
}
