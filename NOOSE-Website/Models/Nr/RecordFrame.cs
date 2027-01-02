using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Nr;

/// <summary>A sentence above the facts, with at most one local link.</summary>
public sealed record NoticeView(string Text, string? LinkText = null, string? Href = null);

/// <summary>Picks the facts of a record head.</summary>
public static class FactSelection
{
    /// <summary>Most facts a record head shows.</summary>
    public const int Limit = 9;

    /// <summary>The first filled candidates, in the order given.</summary>
    public static IReadOnlyList<FactView> Take(IEnumerable<FactView?> candidates, int limit = Limit)
        => candidates.OfType<FactView>().Where(f => !string.IsNullOrWhiteSpace(f.Value)).Take(limit).ToList();
}

/// <summary>The side list of a record: its pages under their groups.</summary>
public static class RecordSideList
{
    /// <summary>One block per group in page order; a count only where everything behind a link is loaded.</summary>
    public static IReadOnlyList<SideBlock> Build(IReadOnlyList<SectionLink> links, string? active,
        IReadOnlyDictionary<string, int>? counts = null)
        => links.GroupBy(l => l.Group)
            .Select(g => new SideBlock(g.Key.Length == 0 ? null : g.Key, g
                .GroupBy(SectionPages.Key)
                .Select(page => Link([.. page], active, counts))
                .ToList()))
            .ToList();

    // open section keeps its address
    private static SideLink Link(IReadOnlyList<SectionLink> page, string? active, IReadOnlyDictionary<string, int>? counts)
    {
        var open = page.FirstOrDefault(l => l.Slug == active);
        var shown = open ?? page[0];
        int? count = counts is not null && page.All(l => counts.ContainsKey(l.Slug)) ? page.Sum(l => counts[l.Slug]) : null;
        return new SideLink(page.Count > 1 ? SectionPages.Key(shown) : shown.Name, shown.Href, count, open is not null, shown.Slug);
    }
}
