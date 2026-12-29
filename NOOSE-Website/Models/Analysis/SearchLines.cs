using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Models.Analysis;

/// <summary>One found entry on its way into the list; built from what the search returned and nothing else.</summary>
/// <param name="Id">Unique in this result.</param>
/// <param name="Text">The place in the text that matched.</param>
/// <param name="Href">Where the entry opens; null where it has no page.</param>
/// <param name="Pickable">A record the selection can take.</param>
/// <param name="Fresh">A watched search reported it since the last look.</param>
public sealed record SearchLine(string Id, SearchHit Hit, string Kind, string Text, string? Href, bool Pickable, bool Fresh)
{
    /// <summary>The person whose head stands for the entry.</summary>
    public string? PersonId => (string.IsNullOrEmpty(Hit.TargetType) ? Hit.Category : Hit.TargetType) == nameof(Person) ? Hit.TargetId : null;

    private string? When => Hit.Timestamp is not { } at ? null : Hit.WholeDay ? ReminderTimes.Stamp(at, hasTime: false) : MonthWords.Moment(at);

    /// <summary>Under the name: the record a note belongs to, who did it, else the file number.</summary>
    private string? Side => SearchCatalog.Shape(Hit.Category) switch
    {
        SearchHitShape.Content when !string.IsNullOrEmpty(Hit.TargetType) => $"{SearchCatalog.German(Hit.TargetType)} {Hit.CaseNumber}".TrimEnd(),
        SearchHitShape.Log => Hit.Actor,
        _ => string.IsNullOrWhiteSpace(Hit.CaseNumber) ? null : Hit.CaseNumber,
    };

    /// <summary>The row with the picture and the preview of its entry.</summary>
    /// <param name="person">Row details of the person, under the viewer's rights.</param>
    public RowView View(PersonRowExtras? person)
    {
        var name = string.IsNullOrWhiteSpace(Hit.Title) ? Kind : PageText.Commas(Hit.Title);
        var said = string.IsNullOrWhiteSpace(Hit.Snippet) ? null : PageText.Commas(Hit.Snippet);
        var record = Hit.Category == nameof(Person) ? person : null;
        return new RowView(Id, Href ?? string.Empty, name, Side, Text, new LevelView(Kind, 0, 0),
            Fresh ? "Neu" : When, Fresh, null,
            SearchScenes.Of(Hit.Category, name, Side, said, Href, person?.Look),
            new PreviewView(said ?? record?.Summary, Href is null ? "Dieser Eintrag hat keine eigene Seite." : record?.Urgent,
                [("Aktenzeichen", Hit.CaseNumber), ("Gruppe", record?.Group ?? string.Empty), ("Wann", When ?? string.Empty), ("Von", Hit.Actor ?? string.Empty)]))
        {
            // the row has it
            Short = said is null ? null : string.Empty,
        };
    }
}

/// <summary>Turns a result into the lines and the kinds the page shows.</summary>
public static class SearchLines
{
    /// <summary>Characters kept on each side of the match in a row.</summary>
    public const int Around = 38;

    /// <summary>A kind of hits as the narrow side list says it.</summary>
    public static string SideName(string plural) => plural switch
    {
        "Öffentliche Ausschreibungen" => "Ausschreibungen",
        "Öffentliche Fraktionsprofile" => "Fraktionsprofile",
        "Öffentliche Lageberichte" => "Öffentl. Lageberichte",
        "Öffentliche Warnungen" => "Öffentl. Warnungen",
        "Verpflegungsanforderungen" => "Verpflegung",
        "Gegenaufklärungs-Regeln" => "Gegenaufklärung",
        "Bewerbungs-Nachrichten" => "Bewerbungspost",
        _ => plural,
    };

    /// <summary>Every shown hit, the best first; one kind keeps the order of its own search.</summary>
    /// <param name="fresh">Keys a watched search reported.</param>
    public static IReadOnlyList<SearchLine> Of(SearchResults results, string? facet, string? query, IReadOnlySet<string> fresh)
    {
        var hits = facet is null
            ? SearchRelevance.Across(query, results.Groups.SelectMany(g => g.Hit))
            : results.Groups.Where(g => g.Category == facet).SelectMany(g => g.Hit);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        return hits.Select(hit =>
        {
            var key = SavedSearchRules.Key(hit);
            var times = seen[key] = seen.GetValueOrDefault(key) + 1;
            return new SearchLine(times == 1 ? key : $"{key}#{times}", hit, SearchCatalog.German(hit.Category),
                SearchSnippet.Around(PageText.Commas(hit.Snippet ?? string.Empty), query, Around), Scene.LocalAddress(SearchNavigation.For(hit)),
                SearchSelection.IsSelectable(hit), fresh.Contains(key));
        }).ToList();
    }

    /// <summary>The kinds with hits, most hits first.</summary>
    public static IReadOnlyList<SearchResultGroup> Kinds(SearchResults results)
        => results.Groups.OrderByDescending(g => g.Hit.Count).ToList();

    /// <summary>The hits of a result that a kind leaves standing.</summary>
    public static IEnumerable<SearchHit> Shown(SearchResults results, string? facet)
        => results.Groups.Where(g => facet is null || g.Category == facet).SelectMany(g => g.Hit);

    /// <summary>One result after the kinds the budget had cut off were searched again.</summary>
    public static SearchResults Completed(SearchResults first, SearchResults later)
    {
        var groups = first.Groups
            .Where(g => !first.Incomplete.Contains(g.Category))
            .Concat(later.Groups)
            .OrderBy(g => SearchCatalog.Index(g.Category))
            .ToList();
        return new SearchResults(groups, groups.Sum(g => g.Hit.Count), first.Searched.Concat(later.Searched).Distinct().ToList(),
            later.Incomplete, first.VisibleCategories, first.Elapsed + later.Elapsed);
    }
}
