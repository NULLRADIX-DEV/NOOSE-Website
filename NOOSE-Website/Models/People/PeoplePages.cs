using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.People;

/// <summary>The people list and the pages beside it, as far as the viewer gets them.</summary>
public static class PeoplePages
{
    public const string List = "personen";

    public const string Trash = "papierkorb";

    public const string Merge = "zusammenfuehren";

    public const string MergeRoute = "/personen/zusammenfuehren";

    /// <param name="leadership">Gets the bin.</param>
    /// <param name="mayMerge">Leadership with write access, as the merge service asks.</param>
    public static IReadOnlyList<SectionLink> For(bool leadership, bool mayMerge)
    {
        var pages = new List<SectionLink> { new(List, "Personen", "", "Wen suchst du?", "/personen") };
        if (mayMerge)
        {
            pages.Add(new(Merge, "Zusammenführen", "", "Welche Akten sind dieselbe Person?", MergeRoute));
        }
        if (leadership)
        {
            pages.Add(new(Trash, "Papierkorb", "", "Was wurde gelöscht?", "/papierkorb?tab=personen"));
        }
        return pages;
    }

    /// <summary>The merge page with both records chosen.</summary>
    public static string MergeHref(string? sourceId, string? targetId)
    {
        var query = new[] { ("von", sourceId), ("nach", targetId) }
            .Where(p => !string.IsNullOrWhiteSpace(p.Item2))
            .Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2!)}")
            .ToList();
        return query.Count == 0 ? MergeRoute : $"{MergeRoute}?{string.Join('&', query)}";
    }
}

/// <summary>What the merge page says about the two chosen records.</summary>
public static class MergeWording
{
    public const string Choose = "Wähle die beiden Akten.";

    public const string Same = "Wähle zwei verschiedene Akten.";

    public const string Moves = "Doks, Observationen, Fotos, Angaben, Beziehungen, Verknüpfungen, Tags, Notizen, Quellen, Zugehörigkeiten und Verlauf ziehen um. "
        + "Einstufung und Lebensstatus der Akte, die bleibt, gelten weiter. Bei der Freigabestufe gilt die strengere. "
        + "Sind beide eingestuft, aber auf verschiedenen Stufen, wird daraus EAP.";

    public static string Happens(string source, string target)
        => $"{source} wird zum Decknamen von {target}. Alle Einträge ziehen um, die alte Akte liegt danach im Papierkorb.";
}
