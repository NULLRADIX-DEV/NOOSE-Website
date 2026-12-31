namespace NOOSE_Website.Models.Handbook;

/// <summary>Addresses and words of the handbook pages.</summary>
public static class HandbookPages
{
    public const string Route = "/handbuch";

    /// <summary>The glossary, a chapter of its own in the address.</summary>
    public const string Glossary = "glossar";

    public static string Article(string slug) => $"{Route}/{Uri.EscapeDataString(slug)}";

    public static string Chapter(string slug) => $"{Route}?tab={Uri.EscapeDataString(slug)}";

    /// <summary>Title of a chapter or article, with a word on a withdrawn one.</summary>
    public static string Name(string title, bool visible) => visible ? title : $"{title} (ausgeblendet)";

    public static string Count(int articles) => articles switch
    {
        0 => "wird noch geschrieben",
        1 => "1 Artikel",
        _ => $"{articles} Artikel",
    };

    /// <summary>"3 Treffer für „Akte“".</summary>
    public static string Found(int hits, string search) => $"{(hits == 0 ? "Kein" : hits)} Treffer für „{search.Trim()}“";

    /// <summary>The articles before and after one, across the chapters.</summary>
    public static (HandbookArticleCard? Before, HandbookArticleCard? After) Neighbours(IReadOnlyList<HandbookChapterView> chapters, string slug)
    {
        var all = chapters.SelectMany(c => c.Articles).ToList();
        var at = all.FindIndex(a => a.Slug == slug);
        return at < 0 ? (null, null) : (all.ElementAtOrDefault(at - 1), all.ElementAtOrDefault(at + 1));
    }
}
