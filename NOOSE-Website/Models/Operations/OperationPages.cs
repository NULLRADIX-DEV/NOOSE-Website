using NOOSE_Website.Models.Nr;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Operations;

/// <summary>The operation list and the pages beside it, as far as the viewer gets them.</summary>
public static class OperationPages
{
    public const string List = "operationen";

    public const string Alarms = "einsatzalarme";

    public const string Trash = "papierkorb";

    /// <param name="internalAgent">Gets the alarms; partners do not.</param>
    /// <param name="leadership">Gets the bin.</param>
    public static IReadOnlyList<SectionLink> For(bool internalAgent, bool leadership)
    {
        var pages = new List<SectionLink> { new(List, "Operationen", "", "Welcher Einsatz?", "/operationen") };
        if (internalAgent)
        {
            pages.Add(new(Alarms, "Einsatzalarme", "", "Wer kommt?", "/einsatzalarme"));
        }
        if (leadership)
        {
            pages.Add(new(Trash, "Papierkorb", "", "Was wurde gelöscht?", "/papierkorb?tab=operationen"));
        }
        return pages;
    }

    /// <summary>The side list above the filters; the current page is marked and counts stand where known.</summary>
    public static IReadOnlyList<SideLink> Side(IReadOnlyList<SectionLink> pages, string current,
        int? operations, int? alarms)
        => pages.Select(p => new SideLink(p.Name, p.Href,
                p.Slug == List ? operations : p.Slug == Alarms ? alarms : null, p.Slug == current))
            .ToList();
}
