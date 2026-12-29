using System.Globalization;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Laws;

/// <summary>A paragraph found from the shelf.</summary>
public sealed record LawHit(string Book, string Name, string? Section, string Href);

/// <summary>Addresses, sentences and search of the shelf with the law books.</summary>
public static partial class LawShelf
{
    public const string Route = "/gesetze";

    /// <summary>Most hits listed at once.</summary>
    public const int MaxHits = 100;

    private const int NamedChapters = 3;
    private const int NamedTitles = 3;
    private const int LongestSentence = 220;

    /// <summary>Address of a book; its contents.</summary>
    public static string Address(string book) => $"{Route}/buch/{Uri.EscapeDataString(book.Trim())}";

    /// <summary>Address of the page a paragraph stands on, with the words that led there.</summary>
    public static string Address(string book, string paragraphId, string? search = null)
    {
        var address = $"{Address(book)}?p={Uri.EscapeDataString(paragraphId)}";
        return string.IsNullOrWhiteSpace(search) ? address : $"{address}&q={Uri.EscapeDataString(search.Trim())}";
    }

    /// <summary>"§ 12 Diebstahl".</summary>
    public static string Name(Law law) => $"{law.Paragraph} {law.Title}".Trim();

    /// <summary>What a book is called where little room is; the constitution has no short form of its own.</summary>
    public static string Short(LawBookSummary book) => Constitution().Replace(book.Abbreviation.Trim(), "Verf");

    /// <summary>Full name, unless it only repeats the short one.</summary>
    public static string? FullName(LawBookSummary book)
        => string.Equals(book.Name, Short(book), StringComparison.OrdinalIgnoreCase) ? null : book.Name;

    public static string Count(int paragraphs) => paragraphs == 1 ? "1 Paragraf" : $"{paragraphs} Paragrafen";

    public static string? Changed(LawBookSummary book)
        => book.ChangedAt is { } at
            ? DateTime.SpecifyKind(at, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            : null;

    /// <summary>"112 Paragrafen, zuletzt geändert am 12.12.2026".</summary>
    public static string Stand(LawBookSummary book)
        => Changed(book) is { } at ? $"{Count(book.ParagraphCount)}, zuletzt geändert am {at}" : Count(book.ParagraphCount);

    /// <summary>What a book is about in at most two sentences: its description, else its chapters, else its titles.</summary>
    public static string Summary(LawBookSummary book)
    {
        if (!string.IsNullOrWhiteSpace(book.Description))
        {
            var parts = SentenceEnd().Split(book.Description.Trim());
            return string.Join(' ', parts.Take(2));
        }
        if (book.ParagraphCount == 0)
        {
            return "Noch steht kein Paragraf darin.";
        }
        if (book.Sections.Count > 0)
        {
            var chapters = book.Sections.Take(NamedChapters).Select(Chapter).ToList();
            var rest = book.Sections.Count - chapters.Count;
            var named = book.Sections.Count == 1 ? $"Das Kapitel heißt {chapters[0]}." : $"Kapitel: {NumberWords.Join(rest > 0 ? [.. chapters, Rest(rest)] : chapters)}.";
            return Examples(book) is { } examples && named.Length + examples.Length <= LongestSentence ? $"{named} {examples}" : named;
        }
        return Examples(book) ?? string.Empty;
    }

    private static string Rest(int count) => count == 1 ? "ein weiteres" : $"{count} weitere";

    private static string? Examples(LawBookSummary book)
        => book.Titles.Count == 0 ? null
            : book.Titles.Count >= book.ParagraphCount && book.ParagraphCount <= NamedTitles ? $"Darin steht: {NumberWords.Join(book.Titles)}."
            : $"Darin stehen zum Beispiel {NumberWords.Join(book.Titles.Take(NamedTitles).ToList())}.";

    /// <summary>A chapter without its number: "II. – Straftaten gegen das Leben" is "Straftaten gegen das Leben".</summary>
    public static string Chapter(string section)
    {
        var name = ChapterNumber().Replace(section.Trim(), string.Empty).Trim();
        return name.Length > 0 ? name : section.Trim();
    }

    /// <summary>One sentence under the shelf.</summary>
    public static string Sentence(IReadOnlyCollection<LawBookSummary> books)
    {
        var paragraphs = books.Sum(b => b.ParagraphCount);
        return books.Count == 1
            ? $"Ein Gesetzbuch mit {(paragraphs == 1 ? "einem Paragrafen" : Count(paragraphs))}."
            : $"{books.Count} Gesetzbücher mit {Count(paragraphs)}.";
    }

    /// <summary>"17 Treffer", and how many of them are shown.</summary>
    public static string Found(int hits)
        => hits switch
        {
            0 => "Kein Treffer.",
            1 => "1 Treffer",
            > MaxHits => $"{hits} Treffer, die ersten {MaxHits} stehen hier",
            _ => $"{hits} Treffer",
        };

    /// <summary>True when a paragraph holds the words, in its number, title, chapter, consequence or text.</summary>
    public static bool Matches(Law law, string plainText, string search)
    {
        var s = search.Trim();
        return Has(law.Title) || Has(law.Paragraph) || Has(law.LawBook) || Has(law.Section) || Has(law.Sentence) || Has(plainText) || Has(Name(law));

        bool Has(string? text) => text?.Contains(s, StringComparison.OrdinalIgnoreCase) == true;
    }

    public static LawHit Hit(Law law, string search) => new(law.LawBook, Name(law), law.Section, Address(law.LawBook, law.Id, search));

    /// <summary>Chapters of a book in reading order, each with its first paragraph; one that returns counts again.</summary>
    public static IReadOnlyList<(string Name, string FirstId)> Chapters(IReadOnlyList<Law> paragraphs)
    {
        var chapters = new List<(string, string)>();
        string? last = null;
        foreach (var law in paragraphs)
        {
            var section = law.Section.TrimToNull();
            if (section is not null && !string.Equals(section, last, StringComparison.Ordinal))
            {
                chapters.Add((section, law.Id));
            }
            last = section;
        }
        return chapters;
    }

    [GeneratedRegex(@"(?<=[.!?])(?<!\b(?:Abs|Art|Nr|Ziff|Buchst|bzw|ggf|ca|vgl|gem|inkl|Dr|St|[A-Za-z])\.|\d\.)\s+(?=\p{Lu})")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"^Verfassung\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Constitution();

    [GeneratedRegex(@"^\s*(?:(?:Kapitel|Abschnitt|Teil|Titel|Buch)\s+)?(?:[IVXLC]+|\d+|[A-Z])\s*[.):]\s*(?:[–—-]\s*)?", RegexOptions.CultureInvariant)]
    private static partial Regex ChapterNumber();
}
