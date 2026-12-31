namespace NOOSE_Website.Navigation;

/// <summary>Which handbook article explains the page an agent is on.</summary>
public static class HelpPages
{
    /// <summary>Nav key of the article for a path; null where no article is offered.</summary>
    public static string? KeyFor(string path, string? sectionKey)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["handbuch", ..])
        {
            return null;
        }
        if (parts is ["administration", var slug, ..])
        {
            return AdministrationSections.BySlug(slug)?.HelpKey ?? sectionKey;
        }
        // one article on the layout
        return sectionKey is not null && NavCatalog.ByKey(sectionKey) is { } entry && NavAreaCatalog.IsHub(entry)
            ? NavAreaCatalog.HubKey(NavArea.Akten)
            : sectionKey;
    }
}
