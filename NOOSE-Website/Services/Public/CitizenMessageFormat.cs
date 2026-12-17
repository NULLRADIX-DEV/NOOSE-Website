using System.Net;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Services.Public;

/// <summary>Desk lines to a citizen as rich text: clean on save, plain for other readers.</summary>
/// <remarks>Only desk lines in the citizen thread are HTML; Discord, push and the bell never carry text.</remarks>
public static partial class CitizenMessageFormat
{
    /// <summary>Cap on the stored markup; the visible text keeps the plain message limit.</summary>
    public const int MaxHtmlLength = 20_000;

    /// <summary>Sanitizes a desk line for the citizen; throws on empty, too long or inline pictures.</summary>
    public static string CleanHtml(string? html, int maxTextLength)
    {
        var clean = HtmlCleanup.Clean(html).Trim();
        // portal lacks images
        if (Image().IsMatch(clean))
        {
            throw new InvalidOperationException("Bilder bitte als Anhang senden, nicht im Text.");
        }
        var visible = ToPlain(clean, isHtml: true);
        if (visible.Length == 0)
        {
            throw new InvalidOperationException("Bitte gib einen Text ein.");
        }
        if (visible.Length > maxTextLength)
        {
            throw new InvalidOperationException($"Eine Nachricht fasst höchstens {maxTextLength} Zeichen.");
        }
        if (clean.Length > MaxHtmlLength)
        {
            throw new InvalidOperationException("Die Nachricht ist zu stark formatiert. Bitte kürzen.");
        }
        return clean;
    }

    /// <summary>Plain text to editor paragraphs, one per line, blank lines kept.</summary>
    public static string FromPlain(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }
        var lines = text.Trim().ReplaceLineEndings("\n").Split('\n');
        return string.Concat(lines.Select(l => l.Trim().Length == 0 ? "<p><br></p>" : $"<p>{Escape(l.TrimEnd())}</p>"));
    }

    /// <summary>What the editor starts from for a stored line.</summary>
    public static string ToEditor(string text, bool isHtml) => isHtml ? text : FromPlain(text);

    /// <summary>Readable text with line breaks; not a sanitizer, the result is rendered as text.</summary>
    public static string ToPlain(string? text, bool isHtml)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }
        if (!isHtml)
        {
            return text.Trim();
        }
        var marked = LineBreak().Replace(text, "\n");
        marked = ListItem().Replace(marked, "• ");
        marked = BlockEnd().Replace(marked, "\n");
        var plain = WebUtility.HtmlDecode(Tag().Replace(marked, string.Empty));
        var lines = plain.ReplaceLineEndings("\n").Split('\n').Select(l => l.TrimEnd());
        return BlankRun().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    private static string Escape(string text)
        => text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    [GeneratedRegex(@"<img\b", RegexOptions.IgnoreCase)]
    private static partial Regex Image();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"</(p|div|li|h[1-6]|blockquote|pre|tr)>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankRun();
}
