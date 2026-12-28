using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Library;

/// <summary>What the lists of the library show.</summary>
/// <param name="Show">Key of a preset: pinned ones, or one kind of file.</param>
public sealed record LibraryFilter(string? Show = null, string? Category = null, DocumentClassification? Level = null);

/// <summary>Rows, sections and words of the documents; only of what the service returned.</summary>
public static class DocumentRules
{
    public const string Address = "/dokumente";

    /// <summary>The uploaded files, a sibling page of the documents.</summary>
    public const string Files = "dateien";

    public const string Pinned = "angepinnt";

    public const string Details = "angaben";
    public const string Records = "akten";
    public const string Brief = "kurzbrief";
    public const string Readers = "einsicht";

    /// <summary>What a document without a category is called on its sheet.</summary>
    public const string Kind = "Dokument";

    public const string Newest = "neu";
    public const string ByTitle = "titel";
    public const string ByCategory = "kategorie";
    private const string ByLevel = "freigabe";

    private const string Group = "Dokument";
    private const string NoCategory = "Ohne Kategorie";

    // more would push the orders off the side list, longer names would break its lines
    private const int CategoryLimit = 6;
    private const int CategoryLength = 22;

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(Newest, "Zuletzt geändert"), new(ByTitle, "Nach Titel"), new(ByCategory, "Nach Kategorie"), new(ByLevel, "Nach Freigabe")];

    public static string AddressOf(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    /// <summary>All, the pinned ones and the largest categories.</summary>
    public static IReadOnlyList<FilterPreset<LibraryFilter>> Presets(IReadOnlyList<DocumentListItem> items) =>
        [new("alle", "Alle", new()), new(Pinned, "Angepinnt", new(Pinned)), .. OfCategories(items.Select(i => i.Category))];

    /// <summary>One preset per category, the most used first.</summary>
    public static IEnumerable<FilterPreset<LibraryFilter>> OfCategories(IEnumerable<string?> categories)
        => categories.Where(c => c is { Length: > 0 and <= CategoryLength })
            .GroupBy(c => c!, StringComparer.CurrentCultureIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .Take(CategoryLimit)
            .Select(g => new FilterPreset<LibraryFilter>($"kategorie:{g.Key}", g.Key, new(Category: g.Key)));

    /// <summary>Every category once, by name.</summary>
    public static IReadOnlyList<string> Categories(IEnumerable<string?> categories)
        => categories.OfType<string>().Where(c => c.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    public static bool Matches(DocumentListItem item, LibraryFilter filter, string? search)
        => (filter.Show != Pinned || item.Pinned)
            && In(item.Category, filter.Category)
            && (filter.Level is null || filter.Level == item.Classification)
            && Found(search, item.Title, item.Category);

    public static bool In(string? category, string? wanted)
        => string.IsNullOrEmpty(wanted) || string.Equals(category, wanted, StringComparison.CurrentCultureIgnoreCase);

    public static bool Found(string? search, params string?[] fields)
        => string.IsNullOrWhiteSpace(search) || fields.Any(f => f?.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase) == true);

    /// <summary>The pinned ones lead the newest, every other order stands for itself.</summary>
    public static IReadOnlyList<DocumentListItem> Ordered(IEnumerable<DocumentListItem> items, string order) => (order switch
    {
        ByTitle => items.OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase),
        ByCategory => items.OrderBy(i => string.IsNullOrWhiteSpace(i.Category)).ThenBy(i => i.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase),
        ByLevel => items.OrderBy(i => i.Classification).ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase),
        _ => items.OrderByDescending(i => i.Pinned).ThenByDescending(i => i.Refreshed),
    }).ToList();

    /// <summary>How many there are and when something last changed.</summary>
    public static string Sentence(IReadOnlyList<DocumentListItem> items, bool partner, DateTime nowUtc) => items.Count switch
    {
        0 => partner ? "Für Ihre Behörde ist noch kein Dokument freigegeben." : "Noch kein Dokument, das du lesen kannst.",
        1 => $"Ein Dokument, {Low(ListWording.Changed(items[0].Refreshed, nowUtc))}.",
        _ => $"{items.Count} Dokumente, das neueste {Low(ListWording.Changed(items.Max(i => i.Refreshed), nowUtc))}.",
    };

    private static string Low(string words) => char.ToLowerInvariant(words[0]) + words[1..];

    /// <param name="opening">Start of the text as this viewer reads it, one line per paragraph.</param>
    public static RowView View(DocumentListItem item, string order, string? opening, bool partner)
    {
        var href = AddressOf(item.Id);
        var changed = $"Geändert am {MonthWords.Moment(item.Refreshed)}";
        var preview = new PreviewView(null, null,
        [
            ("Kategorie", item.Category ?? NoCategory),
            // partners never read levels
            ("Freigabe", partner ? string.Empty : FilterChoices.LevelName(item.Classification)),
            ("Geändert", MonthWords.Moment(item.Refreshed)),
        ]);
        return new RowView(item.Id, href, item.Title, MonthWords.Day(item.Refreshed), item.Category ?? NoCategory, null,
            Level(item.Classification, partner), false, Heading(item, order),
            Scenes.Scenes.Paper(item.Category ?? Kind, item.Title, changed, opening, false, href) with
            {
                Labels = [new Scenes.SceneLabel("u", "Dokument öffnen", Href: href)],
            }, preview)
        {
            Short = opening is null ? string.Empty : ListWording.Summary(opening) ?? string.Empty,
        };
    }

    /// <summary>The level in a word where it keeps someone out.</summary>
    public static string? Level(DocumentClassification level, bool partner)
        => partner || !DocumentClassificationRules.IsRestricted(level) ? null : FilterChoices.LevelName(level);

    private static string? Heading(DocumentListItem item, string order) => order switch
    {
        ByTitle => null,
        ByCategory => item.Category ?? NoCategory,
        ByLevel => FilterChoices.LevelName(item.Classification),
        _ => item.Pinned ? "Angepinnt" : MonthWords.Month(item.Refreshed),
    };

    /// <summary>The start of a stored text without the tag or mention that was cut in half at its end.</summary>
    public static string? Opening(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }
        var whole = html.LastIndexOf('<') > html.LastIndexOf('>') ? html[..html.LastIndexOf('<')] : html;
        var mention = whole.LastIndexOf("@{", StringComparison.Ordinal);
        return mention > whole.LastIndexOf('}') ? whole[..mention] : whole;
    }

    /// <summary>The pages of one document; partners read it and its details, nothing about our records.</summary>
    /// <param name="readers">The viewer may see and change who reads it.</param>
    public static IReadOnlyList<SectionLink> Sections(string id, bool partner, bool readers)
    {
        var record = AddressOf(id);
        SectionLink Page(string slug, string name, string question) => new(slug, name, Group, question, $"{record}?tab={slug}");
        var links = new List<SectionLink>
        {
            new(OrgSections.List, "Alle Dokumente", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Lesen", Group, string.Empty, record),
            Page(Details, "Angaben", "Was gehört dazu?"),
        };
        if (!partner)
        {
            links.Add(Page(Records, "Akten", "Wo hängt es an?"));
            links.Add(Page(Brief, "FIBI-Kurzbrief", "Worum geht es kurz gesagt?"));
        }
        if (readers)
        {
            links.Add(Page(Readers, "Einsicht", "Wer darf es lesen?"));
        }
        return links;
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List) ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>"Leitfaden, zuletzt geändert am 24. Dezember".</summary>
    public static string Line(Document document, DateTime nowUtc)
        => $"{document.Category ?? Kind}, {Low(ListWording.Changed(document.ModifiedAt ?? document.CreatedAt, nowUtc))}";

    /// <param name="tags">Null where the viewer gets none.</param>
    public static IReadOnlyList<FactView> Facts(Document document, bool partner, IReadOnlyList<string>? tags) =>
    [
        new("Kategorie", document.Category ?? NoCategory),
        new("Freigabe", partner ? null : DocumentClassificationDisplay.Label(document.SecrecyLevel)),
        new("Geschrieben", MonthWords.Moment(document.CreatedAt)),
        new("Geändert", document.ModifiedAt is { } changed ? MonthWords.Moment(changed) : null),
        new("Aus Google Docs", document.ImportedAt is { } at ? $"{MonthWords.Moment(at)}{(document.ImportedHtml is null ? ", bearbeitbare Kopie" : string.Empty)}" : null),
        new("Angepinnt", document.Pinned ? "Steht oben in der Bibliothek" : null),
        new("Tags", tags is null ? null : tags.Count == 0 ? "Keine" : string.Join(", ", tags)),
    ];

    /// <summary>The records a document hangs on, as entries; the web shows them around it.</summary>
    public static IReadOnlyList<EntryView> Attachments(IReadOnlyList<DocumentAttachment> records)
    {
        var contacts = records.Select(r => (r.Display, r.Href)).ToList();
        return records.Select((r, i) => new EntryView(r.Display, RecordTypeDisplay.Name(r.EntityType), Href: r.Href,
            Scene: RecordEntries.Web(contacts, i))).ToList();
    }
}
