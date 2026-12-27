namespace NOOSE_Website.Navigation.Shell;

/// <summary>A section a page offers in the side list.</summary>
public sealed record PageSection(string Slug, string Label, string? Group, int? Badge, string? Href = null);

/// <summary>One line of the side list.</summary>
public sealed record SideLink(string Label, string Href, int? Count, bool Current, string? Slug = null);

/// <summary>A run of side links under an optional title.</summary>
public sealed record SideBlock(string? Title, IReadOnlyList<SideLink> Links);

/// <summary>Builds the side list: bundle siblings, then the page's sections.</summary>
public static class SideNavBuilder
{
    /// <summary>From this many sections each group gets its own block.</summary>
    public const int LongPage = 15;

    /// <summary>Blocks of one page; a lone block carries no title.</summary>
    public static IReadOnlyList<SideBlock> Build(NavEntry? current, IReadOnlyList<NavEntry> siblings,
        string path, IReadOnlyList<PageSection> sections, string? activeSlug, Func<NavEntry, int> count)
    {
        var blocks = new List<SideBlock>();

        if (current is not null && siblings.Count > 1)
        {
            blocks.Add(new SideBlock(NavAreaCatalog.BundleOf(current.Key)?.Label, siblings
                .Select(e => new SideLink(e.Label, e.Route, e.BadgeKey is null ? null : count(e), e.Key == current.Key))
                .ToList()));
        }

        // one section is no choice
        if (sections.Count > 1)
        {
            var page = "/" + path.Split('?', '#')[0].Trim('/');
            var active = sections.FirstOrDefault(s => s.Slug == activeSlug) ?? sections[0];
            // own address: plain link
            SideLink Link(PageSection s)
                => new(s.Label, s.Href ?? $"{page}?tab={Uri.EscapeDataString(s.Slug)}", s.Badge, s == active,
                    s.Href is null ? s.Slug : null);

            if (sections.Count >= LongPage && sections.Any(s => s.Group is not null))
            {
                blocks.AddRange(sections.GroupBy(s => s.Group ?? current?.Label)
                    .Select(g => new SideBlock(g.Key, g.Select(Link).ToList())));
            }
            else
            {
                blocks.Add(new SideBlock(current?.Label, sections.Select(Link).ToList()));
            }
        }

        return blocks.Count == 1 ? [blocks[0] with { Title = null }] : blocks;
    }
}
