using NOOSE_Website.Navigation;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>The side list of the Administration workspace: the open group in full, every other group as one line.</summary>
public static class WorkspaceSide
{
    /// <summary>Heading above the other groups.</summary>
    public const string Elsewhere = "Andere Bereiche";

    /// <param name="slug">The open section; an unknown one opens the first group without a mark.</param>
    /// <param name="unread">Unread messages of the chat.</param>
    public static IReadOnlyList<SideBlock> Blocks(string? slug, int unread)
    {
        var open = AdministrationSections.BySlug(slug);
        var group = (open ?? AdministrationSections.All[0]).Group;
        var own = AdministrationSections.All.Where(s => s.Group == group)
            .Select(s => new SideLink(s.Label, AdministrationSections.Route(s), Unread(s, unread), s == open));
        var others = AdministrationSections.All.GroupBy(s => s.Group).Where(g => g.Key != group)
            .Select(g => new SideLink(g.Count() == 1 ? g.First().Label : g.Key, AdministrationSections.Route(g.First()), null, false));
        return [new SideBlock(group, own.ToList()), new SideBlock(Elsewhere, others.ToList())];
    }

    // only the chat carries a count
    private static int? Unread(AdministrationSections.Section section, int unread)
        => section.Slug == AdministrationChatRules.Slug && unread > 0 ? unread : null;
}
