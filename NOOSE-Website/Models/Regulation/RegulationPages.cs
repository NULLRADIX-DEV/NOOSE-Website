using System.Globalization;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Presentations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Regulation;

/// <summary>What the regulation page shows.</summary>
public enum RegulationShow
{
    Overview,
    Section,
    Repealed,
    Trash,
}

/// <summary>The open place of the regulation; a section only where one is open.</summary>
public sealed record RegulationPlace(RegulationShow Show, RegulationSectionView? Section = null);

/// <summary>Addresses, side list and words of the service regulation; only of what the service returned.</summary>
public static class RegulationPages
{
    public const string Route = "/dienstverordnung";

    /// <summary>The section list as a whole; older links carry it beside a paragraph.</summary>
    public const string All = "vorschriften";

    public const string Repealed = "aufgehoben";
    public const string Trash = "papierkorb";

    // the pages of one paragraph
    public const string Versions = "fassungen";
    public const string Receipts = "kenntnisnahme";
    public const string Links = "verknuepfungen";

    private const string Group = "Absatz";

    /// <summary>Lines a topic of the overview shows.</summary>
    public const int RowLimit = 6;

    /// <summary>A section in the address.</summary>
    public static string Slug(string sectionId) => "a-" + sectionId[..Math.Min(8, sectionId.Length)];

    /// <summary>Element a link to a paragraph scrolls to.</summary>
    public static string Anchor(string paragraphId) => "absatz-" + paragraphId;

    public static string OfSection(string sectionId) => $"{Route}?abschnitt={Slug(sectionId)}";

    /// <summary>A paragraph at its place in the regulation.</summary>
    /// <param name="search">Words marked in the text.</param>
    public static string InPlace(RegulationParagraphRow paragraph, string? search = null)
        => (paragraph.IsRepealed ? $"{Route}?tab={Repealed}" : OfSection(paragraph.SectionId)) + $"&absatz={Uri.EscapeDataString(paragraph.Id)}"
            + (string.IsNullOrWhiteSpace(search) ? string.Empty : $"&q={Uri.EscapeDataString(search.Trim())}");

    /// <summary>A paragraph on its own page.</summary>
    public static string Paragraph(string id) => $"{Route}/absatz/{Uri.EscapeDataString(id)}";

    /// <summary>"3. Ausrüstung"; the foreword has no number.</summary>
    public static string Name(RegulationSectionView section) => section.IsPreamble ? section.Title : $"{section.Number}.\u00a0{section.Title}";

    /// <summary>The place an address means; whatever is unknown or closed to the viewer shows the overview.</summary>
    /// <param name="tab">Also holds a section in older links.</param>
    public static RegulationPlace Find(RegulationDocument document, string? tab, string? section, string? paragraph, bool mayTrash)
    {
        if (!string.IsNullOrEmpty(paragraph))
        {
            if (document.Sections.FirstOrDefault(s => s.Paragraphs.Any(p => p.Id == paragraph)) is { } holder)
            {
                return new(RegulationShow.Section, holder);
            }
            if (document.Repealed.Any(p => p.Id == paragraph))
            {
                return new(RegulationShow.Repealed);
            }
        }
        var slug = section ?? (tab?.StartsWith("a-", StringComparison.Ordinal) == true ? tab : null);
        if (slug is not null && document.Sections.FirstOrDefault(s => Slug(s.Id) == slug) is { } named)
        {
            return new(RegulationShow.Section, named);
        }
        return tab switch
        {
            Repealed when document.Repealed.Count > 0 => new(RegulationShow.Repealed),
            Trash when mayTrash => new(RegulationShow.Trash),
            _ => new(RegulationShow.Overview),
        };
    }

    /// <summary>The sections before and after one.</summary>
    public static (RegulationSectionView? Before, RegulationSectionView? After) Neighbours(RegulationDocument document, RegulationSectionView section)
    {
        var at = document.Sections.ToList().FindIndex(s => s.Id == section.Id);
        return (at > 0 ? document.Sections[at - 1] : null, at >= 0 && at < document.Sections.Count - 1 ? document.Sections[at + 1] : null);
    }

    /// <summary>What waits for the reader, in one sentence.</summary>
    public static string Waiting(int open) => open switch
    {
        0 => "Gerade wartet nichts auf dich.",
        1 => "Ein Absatz wartet auf deine Kenntnisnahme.",
        _ => $"{Upper(ListWording.Count(open))} Absätze warten auf deine Kenntnisnahme.",
    };

    private static string Upper(string words) => char.ToUpper(words[0], CultureInfo.InvariantCulture) + words[1..];

    /// <summary>"Stand 12.12.2026, 41 Absätze in 8 Abschnitten."</summary>
    public static string State(RegulationDocument document)
    {
        var paragraphs = document.Sections.Sum(s => s.Paragraphs.Count);
        var words = $"{Count(paragraphs)} in {(document.Sections.Count == 1 ? "einem Abschnitt" : $"{document.Sections.Count} Abschnitten")}.";
        return document.LastChangedAt is { } at ? $"Stand {MonthWords.Local(at):dd.MM.yyyy}, {words}" : words;
    }

    public static string Count(int paragraphs) => paragraphs == 1 ? "1 Absatz" : $"{paragraphs} Absätze";

    /// <summary>The state of a paragraph in words: since or from when it holds, and what holds until then.</summary>
    public static string Validity(RegulationParagraphRow paragraph, DateOnly today)
        => paragraph.ShownValidFrom <= today
            ? $"Fassung {paragraph.ShownVersion}, gilt seit dem {paragraph.ShownValidFrom:dd.MM.yyyy}."
            : $"Fassung {paragraph.ShownVersion}, gilt ab dem {paragraph.ShownValidFrom:dd.MM.yyyy}. {(paragraph.ValidVersion is { } valid ? $"Bis dahin gilt Fassung {valid}." : "Bis dahin gilt keine Fassung.")}";

    /// <summary>The words of a paragraph on a sheet; a click leads to its page.</summary>
    public static Scene Sheet(RegulationParagraphRow paragraph)
        => Scenes.Scenes.Paper(Group, paragraph.Heading, $"Fassung {paragraph.ShownVersion}, gültig ab {paragraph.ShownValidFrom:dd.MM.yyyy}",
            PresentationRules.Lines(MentionParser.Strip(paragraph.ShownHtml)), false, Paragraph(paragraph.Id));

    /// <summary>One card per section, the ones holding something new with a bright tab.</summary>
    public static Scene Cards(IReadOnlyList<RegulationSectionView> sections, int current = -1)
        => ReferenceScenes.Cards(sections.Count, current, Places(sections, s => s.OpenCount > 0));

    /// <summary>One card per paragraph.</summary>
    public static Scene Cards(IReadOnlyList<RegulationParagraphRow> paragraphs, int current = -1)
        => ReferenceScenes.Cards(paragraphs.Count, current, Places(paragraphs, p => p.MustAcknowledge));

    private static IEnumerable<int> Places<T>(IReadOnlyList<T> all, Func<T, bool> open)
        => Enumerable.Range(0, all.Count).Where(i => open(all[i]));

    /// <summary>What the reader still owes, the oldest first.</summary>
    public static IReadOnlyList<EntryView> Open(RegulationDocument document)
        => document.Sections.SelectMany(s => s.Paragraphs.Where(p => p.MustAcknowledge).Select(p => (Section: s, Row: p)))
            .OrderBy(x => x.Row.ShownPublishedAt).Select(x => Line(x.Row, x.Section)).ToList();

    /// <summary>What changed last.</summary>
    public static IReadOnlyList<EntryView> Changed(RegulationDocument document)
        => document.Sections.SelectMany(s => s.Paragraphs.Select(p => (Section: s, Row: p)))
            .OrderByDescending(x => x.Row.ShownPublishedAt).Take(RowLimit).Select(x => Line(x.Row, x.Section)).ToList();

    private static EntryView Line(RegulationParagraphRow row, RegulationSectionView section)
        => new(row.Heading, RecordEntries.Date(row.ShownPublishedAt), Name(section), Href: Paragraph(row.Id), Scene: Sheet(row));

    /// <summary>The sections as lines; pointing at one pulls its card.</summary>
    public static IReadOnlyList<EntryView> Sections(RegulationDocument document)
        => document.Sections.Select((s, i) => new EntryView(s.Title, s.Number is { } n ? $"Abschnitt {n}" : "Vorwort",
            s.OpenCount > 0 ? $"{s.OpenCount} neu" : Count(s.Paragraphs.Count), Href: OfSection(s.Id), Urgent: s.OpenCount > 0,
            Scene: Cards(document.Sections, i))).ToList();

    /// <summary>The pages of one paragraph.</summary>
    /// <param name="quota">The viewer may see who has read it.</param>
    public static IReadOnlyList<SectionLink> Of(RegulationParagraphView view, bool quota)
    {
        var record = Paragraph(view.Row.Id);
        SectionLink Page(string slug, string name, string question) => new(slug, name, Group, question, $"{record}?tab={slug}");
        var links = new List<SectionLink>
        {
            new(OrgSections.List, view.Row.IsRepealed ? "Aufgehobene Absätze" : "Zum Abschnitt", string.Empty, string.Empty, InPlace(view.Row)),
            new(OrgSections.Overview, "Lesen", Group, string.Empty, record),
            Page(Versions, "Fassungen", "Was hat sich geändert?"),
        };
        // nobody owes a repealed paragraph
        if (quota && !view.Row.IsRepealed)
        {
            links.Add(Page(Receipts, "Kenntnisnahme", "Wer hat es gelesen?"));
        }
        links.Add(Page(Links, "Verknüpfungen", "Womit hängt er zusammen?"));
        return links;
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List) ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>Every version of a paragraph, the newest first; a click reads it.</summary>
    public static IReadOnlyList<EntryView> History(RegulationParagraphView view)
    {
        var dates = view.Versions.Select(v => v.ValidFrom.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)).ToList();
        return view.Versions.Select((v, i) => new EntryView($"Fassung {v.Version}{(v.Version == view.Row.CurrentVersion ? ", die neueste" : string.Empty)}",
            $"ab {dates[i]}", $"{Author(v)}{MonthWords.Moment(v.PublishedAt)}, für: {RegulationAudienceText(v)}{(v.RequiresAcknowledgment ? ", mit Kenntnisnahme" : string.Empty)}",
            v.Heading == view.Row.Heading ? v.ChangeNote : $"{v.ChangeNote} (Überschrift: {v.Heading})", $"{Paragraph(view.Row.Id)}?fassung={v.Version}",
            Scene: RecordEntries.Path(dates, i) ?? Scenes.Scenes.Figure("schrift"))).ToList();
    }

    private static string Author(RegulationVersionView version)
        => string.IsNullOrWhiteSpace(version.PublishedByName) ? string.Empty : $"{version.PublishedByName}, ";

    private static string RegulationAudienceText(RegulationVersionView version) => Enums.RegulationAudienceDisplay.Label(version.Audience);

    /// <summary>One agent of the audience with the version read last.</summary>
    public static EntryView Reader(RegulationAudienceRow row)
        => new(row.Codename, row.AcknowledgedAt is { } at ? MonthWords.Moment(at) : "Noch nie", row.AcknowledgedVersion is { } version ? $"Fassung {version}" : null)
        {
            Agents = NamedAgent.Of(row.AgentId, row.Codename),
        };
}
