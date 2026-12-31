namespace NOOSE_Website.Models.Nr;

/// <summary>Stored or composed words as a page shows them.</summary>
public static class PageText
{
    // trimmed before mark
    private static readonly char[] Loose = [' ', '\u00a0', '\t', '\r', '\n', ',', ';', ':', '.', '-', '–', '—', '/', '(', '[', '„', '·', '&'];

    private static readonly char[] Gaps = [' ', '\t', '\r', '\n'];

    // their dot stays
    private static readonly HashSet<string> Shortened = new(StringComparer.OrdinalIgnoreCase)
    {
        "usw", "etc", "bzw", "ggf", "evtl", "inkl", "ca", "Nr", "Str", "Tel", "Abs", "Dr", "Jr", "Sr", "St", "Co", "Inc", "Corp", "Ltd",
    };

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
            // split long words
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
    public static string Commas(string text) => text.Split(" · ").Aggregate(Then);

    /// <summary>A text without its closing full stop, for a join that goes on.</summary>
    public static string Open(string text)
    {
        var trimmed = text.TrimEnd();
        var last = trimmed[(trimmed.LastIndexOfAny(Gaps) + 1)..];
        // dates, initials, abbreviations
        return last.Length > 2 && last[^1] == '.' && last.IndexOf('.') == last.Length - 1 && !last[..^1].All(char.IsDigit) && !Shortened.Contains(last[..^1])
            ? trimmed[..^1]
            : trimmed;
    }

    /// <summary>Joins with a comma; two sentences where the first already asks or exclaims.</summary>
    public static string Then(string words, string rest)
    {
        var open = Open(words);
        return open.Length == 0 ? rest
            : open[^1] is '!' or '?' or '…' && rest.Length > 0 ? $"{open} {char.ToUpperInvariant(rest[0])}{rest[1..]}"
            : $"{open}, {rest}";
    }
}
