using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Infrastructure.Presentations;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Presentations;

/// <summary>Which presentations the list shows.</summary>
public sealed record PresentationFilter(bool OnlyMine = false);

/// <summary>A presentation with what runs of it right now.</summary>
/// <param name="Mine">The viewer owns it.</param>
/// <param name="Live">The running session the viewer may join.</param>
public sealed record PresentationRow(PresentationListItem Item, bool Mine, LiveSessionSnapshot? Live);

/// <summary>Rows, sections and words of the presentations; only of what the services returned.</summary>
public static partial class PresentationRules
{
    public const string Address = "/praesentationen";

    /// <summary>Linked records of a presentation.</summary>
    public const string Links = "verknuepfungen";

    /// <summary>Title and audience in the editor.</summary>
    public const string Settings = "angaben";

    /// <summary>The Google decks in the editor.</summary>
    public const string Imports = "importe";

    private const string Mine = "meine";
    private const string Group = "Präsentation";
    private const string ByName = "titel";

    [GeneratedRegex(@"</(?:p|li|h[1-6]|tr|div|blockquote)>|<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("neu", "Zuletzt geändert"), new(ByName, "Nach Titel")];

    public static IReadOnlyList<FilterPreset<PresentationFilter>> Presets { get; } =
        [new("alle", "Alle", new()), new(Mine, "Meine", new(OnlyMine: true))];

    public static string AddressOf(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    public static string LiveAddress(string id) => $"{AddressOf(id)}/live";

    public static string? KeyOf(PresentationFilter filter) => filter.OnlyMine ? Mine : null;

    public static PresentationFilter Read(string? key) => new(key == Mine);

    public static bool Matches(PresentationRow row, PresentationFilter filter, string? search)
        => (!filter.OnlyMine || row.Mine)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.Item.Title, row.Item.Description, row.Item.OwnerCodename }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase) == true));

    /// <summary>What runs stands first, then the chosen order.</summary>
    public static IReadOnlyList<PresentationRow> Ordered(IEnumerable<PresentationRow> rows, string order)
    {
        var live = rows.OrderByDescending(r => r.Live is not null);
        return (order == ByName
            ? live.ThenBy(r => r.Item.Title, StringComparer.CurrentCultureIgnoreCase)
            : live.ThenByDescending(r => r.Item.UpdatedAt)).ToList();
    }

    /// <summary>"1 Folie", "12 Folien"; the presentations write every number as a figure.</summary>
    public static string Slides(int count) => count == 1 ? "1 Folie" : $"{WhenWords.Number(count, figures: true)} Folien";

    /// <summary>"Öffentlich (alle Agenten)" and the like as the end of a sentence.</summary>
    public static string Audience(PresentationAccess access, string label)
        => access == PresentationAccess.Public ? "Alle Agenten" : access == PresentationAccess.Private ? "Nur Eingeladene" : label;

    /// <summary>How many there are and how many of them are the viewer's.</summary>
    public static string Sentence(IReadOnlyList<PresentationRow> rows)
    {
        var own = rows.Count(r => r.Mine);
        var mine = own switch
        {
            0 => string.Empty,
            1 => ", 1 davon ist von dir",
            _ => $", {WhenWords.Number(own, figures: true)} davon sind von dir",
        };
        return rows.Count switch
        {
            0 => "Noch keine Präsentation, die du sehen kannst.",
            1 => own == 1 ? "1 Präsentation, sie ist von dir." : "1 Präsentation.",
            _ => $"{WhenWords.Number(rows.Count, figures: true)} Präsentationen{mine}.",
        };
    }

    public static string Watching(int viewers) => viewers switch
    {
        0 => "noch sieht niemand zu",
        1 => "1 Person sieht zu",
        _ => $"{WhenWords.Number(viewers, figures: true)} sehen zu",
    };

    /// <param name="cover">Its first slide.</param>
    public static RowView View(PresentationRow row, string order, PresentationCover? cover)
    {
        var item = row.Item;
        var foot = $"{Slides(item.SlideCount)} von {item.OwnerCodename}";
        var preview = new PreviewView(item.Title, row.Live is { } live ? $"{live.PresenterCodename} führt gerade vor, {Watching(live.ViewerCodenames.Count)}" : null,
        [
            ("Für", Audience(item.Access, item.AccessLabel)),
            ("Von", item.OwnerCodename),
            ("Geändert", MonthWords.Moment(item.UpdatedAt)),
        ], item.Description) { Agents = NamedAgent.Of(item.OwnerId, item.OwnerCodename) };
        return new RowView(item.Id, AddressOf(item.Id), item.Title, MonthWords.Day(item.UpdatedAt), $"{Slides(item.SlideCount)}, {item.OwnerCodename}",
            null, row.Live is null ? (item.Access == PresentationAccess.Public ? null : Audience(item.Access, item.AccessLabel)) : "Läuft gerade",
            row.Live is not null, row.Live is not null ? "Läuft gerade" : order == ByName ? null : MonthWords.Month(item.UpdatedAt),
            DutyScenes.Cover(cover, item.Title, foot, AddressOf(item.Id)), preview)
        {
            Short = ListWording.Summary(item.Description) ?? string.Empty,
        };
    }

    /// <summary>The pages of one presentation.</summary>
    public static IReadOnlyList<SectionLink> Sections(PresentationView view)
    {
        var record = AddressOf(view.Presentation.Id);
        var links = new List<SectionLink>
        {
            new(OrgSections.List, "Alle Präsentationen", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Folien", Group, string.Empty, record),
            new(Links, "Akten", Group, "Worum dreht es sich?", $"{record}?tab={Links}"),
        };
        if (view.MayManage)
        {
            links.Add(new(OrgSections.Edit, "Bearbeiten", Group, string.Empty, $"{record}/bearbeiten"));
        }
        return links;
    }

    /// <summary>The pages of the editor.</summary>
    public static IReadOnlyList<SectionLink> EditSections(string id, int imports)
    {
        var editor = $"{AddressOf(id)}/bearbeiten";
        var links = new List<SectionLink>
        {
            new(OrgSections.List, "Zur Präsentation", string.Empty, string.Empty, AddressOf(id)),
            new(OrgSections.Overview, "Folien", "Bearbeiten", string.Empty, editor),
            new(Settings, "Titel und Sichtbarkeit", "Bearbeiten", "Wer soll sie sehen?", $"{editor}?tab={Settings}"),
        };
        if (imports > 0)
        {
            links.Add(new(Imports, "Aus Google Slides", "Bearbeiten", "Was kam aus Google Slides?", $"{editor}?tab={Imports}"));
        }
        return links;
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug is not (OrgSections.List or OrgSections.Edit))
            ?? links.First(l => l.Slug == OrgSections.Overview);

    /// <summary>What the presentation is about, else what it holds.</summary>
    public static string Summary(PresentationView view)
        => ListWording.Summary(view.Presentation.Description)
            ?? (view.Slides.Count == 0 ? "Noch ohne Folien." : $"{Slides(view.Slides.Count)} von {view.OwnerCodename}.");

    public static IReadOnlyList<FactView> Facts(PresentationView view) =>
    [
        new("Für", Audience(view.Presentation.Access, view.AccessLabel)),
        FactView.Agent("Von", view.Presentation.OwnerId, view.OwnerCodename),
        new("Geändert", MonthWords.Day(view.Presentation.ModifiedAt ?? view.Presentation.CreatedAt)),
    ];

    /// <summary>One imported deck as an entry.</summary>
    public static EntryView Import(PresentationFileItem file) => new(file.Title, MonthWords.Moment(file.ImportedAt),
        $"{file.PageCount} {(file.PageCount == 1 ? "Seite" : "Seiten")}, {Slides(file.SlideCount)} davon hier, von {file.ImportedByCodename}",
        file.SourceKind switch
        {
            ImportSourceKind.Link => "Über den Freigabe-Link geholt.",
            ImportSourceKind.Drive => "Über die Google-Anmeldung geholt.",
            _ => "Als Datei hochgeladen.",
        }) { Agents = NamedAgent.Of(file.ImportedById, file.ImportedByCodename) };

    /// <summary>A slide's name in the strip and for screen readers.</summary>
    public static string Name(PresentationSlide slide)
        => !string.IsNullOrWhiteSpace(slide.Title) ? slide.Title
            : slide.Layout == SlideLayout.PdfPage ? $"Google-Folie {slide.PageNumber}"
            : ListWording.Summary(slide.BodyHtml) ?? PresentationDisplay.Name(slide.Layout);

    public static PresentationCover CoverOf(PresentationSlide slide)
        => new(slide.PresentationId, slide.Layout, slide.Title, Lines(slide.BodyHtml), PresentationDisplay.HasImage(slide.Layout) ? slide.ImageId : null);

    /// <summary>The text of a slide, one line per paragraph; null when there is none.</summary>
    public static string? Lines(string? html)
    {
        var lines = BlockEnd().Split(html ?? string.Empty).Select(HtmlCleanup.PlainText).Where(l => l.Length > 0).ToList();
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }
}
