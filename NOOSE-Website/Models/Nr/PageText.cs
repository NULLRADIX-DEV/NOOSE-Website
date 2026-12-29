namespace NOOSE_Website.Models.Nr;

/// <summary>Stored or composed words as a page shows them.</summary>
public static class PageText
{
    // never left before the mark
    private static readonly char[] Loose = [' ', '\u00a0', '\t', '\r', '\n', ',', ';', ':', '.', '-', '–', '—', '/', '(', '[', '„', '·', '&'];

    private static readonly char[] Gaps = [' ', '\t', '\r', '\n'];

    /// <summary>Cut at a word within the limit, never inside a surrogate pair.</summary>
    /// <param name="mark">Stands behind a cut text.</param>
    public static string Cut(string text, int limit, string mark = "…")
    {
        if (text.Length <= limit)
        {
            return text;
        }

        var end = limit;
        if (!char.IsWhiteSpace(text[limit]))
        {
            // a long word is split
            var gap = text.LastIndexOfAny(Gaps, limit - 1);
            end = gap > limit / 2 ? gap : limit;
        }
        if (char.IsHighSurrogate(text[end - 1]))
        {
            end--;
        }

        var head = text[..end].TrimEnd();
        var words = head.TrimEnd(Loose);
        return (words.Length > 0 ? words : head) + mark;
    }

    /// <summary>Commas where a composed label joins with a dot.</summary>
    public static string Commas(string text) => text.Replace(" · ", ", ", StringComparison.Ordinal);
}
