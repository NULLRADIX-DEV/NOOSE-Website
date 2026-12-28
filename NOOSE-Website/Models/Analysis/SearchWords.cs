using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What the search page says; every figure is one the search returned to this viewer.</summary>
public static class SearchWords
{
    // names before "und drei weitere"
    private const int NamedKinds = 4;

    /// <summary>How much was found and how much of it is new.</summary>
    public static string Found(SearchResults results, string? facet, int fresh)
    {
        var count = SearchLines.Shown(results, facet).Count();
        var capped = results.Groups.Any(g => g.Capped && (facet is null || g.Category == facet));
        var hits = NumberWords.Count(count, "ein Treffer", "Treffer");
        var sentence = facet is not null || results.Groups.Count == 1
            ? $"{(capped ? $"Die ersten {hits}" : NumberWords.Start(hits))} unter {SearchCatalog.Plural(facet ?? results.Groups[0].Category)}."
              + (capped ? " Such genauer, dann siehst du auch die übrigen." : string.Empty)
            : $"{(capped ? $"Mindestens {hits}" : NumberWords.Start(hits))} in {NumberWords.Of(results.Groups.Count)} Arten von Einträgen.";
        return fresh switch
        {
            0 => sentence,
            1 => $"{sentence} Einer davon ist neu seit deinem letzten Blick.",
            _ => $"{sentence} {NumberWords.Start(NumberWords.Of(fresh))} davon sind neu seit deinem letzten Blick.",
        };
    }

    /// <summary>Nothing found, and where was looked.</summary>
    public static string Nothing(string? text, SearchResults results)
        => $"{(string.IsNullOrWhiteSpace(text) ? "Dazu" : $"Zu „{text.Trim()}“")} gibt es nichts. "
           + $"Durchsucht {NumberWords.Verb(results.Searched.Count, "wurde", "wurden")} {NumberWords.Count(results.Searched.Count, "eine Art", "Arten")} von Einträgen, alles, was du sehen darfst.";

    /// <summary>The kinds the time did not reach; null when it reached all.</summary>
    public static string? Unfinished(SearchResults results)
    {
        if (results.Incomplete.Count == 0)
        {
            return null;
        }
        var names = results.Incomplete.Select(c => SearchCatalog.Plural(c)).ToList();
        var left = names.Count - NamedKinds;
        // a single one is named too
        var shown = left > 1 ? [.. names.Take(NamedKinds), $"{NumberWords.Of(left)} weitere Arten"] : names;
        return $"Die Zeit reichte nicht für {NumberWords.Join(shown)}. Dass dort nichts steht, heißt also nicht, dass es nichts gibt.";
    }

    /// <summary>How far the last search got.</summary>
    public static string Looked(SearchResults results)
        => $"Zuletzt: {results.Searched.Count} von {results.VisibleCategories} Arten durchsucht, in {results.Elapsed.TotalSeconds.ToString("0.0", NumberWords.German)} Sekunden.";

    /// <summary>The long explanation.</summary>
    public static IReadOnlyList<string> How(SearchResults? last, bool tags)
    {
        var words = new List<string>
        {
            "Gesucht wird in allem, was du sehen darfst: Akten, Inhalte und deine eigenen Einträge. Eingestufte Akten erscheinen nur mit der passenden Freigabe.",
            "Es gibt keine Vorfilter. Die Arten an der Seite schränken nur das Ergebnis ein, damit du dir keine Treffer wegklickst.",
            "Die Smart-Suche findet Wörter auch mit Tippfehlern und solche, die nur ähnlich klingen.",
            "Der Deep-Scan liest alle Nebenfelder mit: Steckbrief, Telefonnummern, Fahrzeuge, Orte und Waffen. Er findet mehr und braucht länger.",
            "Das Archiv bleibt sonst außen vor.",
        };
        if (tags)
        {
            words.Add(Tagless);
        }
        if (last is { VisibleCategories: > 0 })
        {
            words.Add(Looked(last));
        }
        return words;
    }

    // derived: a written list goes stale
    /// <summary>What a choice of tags leaves out.</summary>
    public static readonly string Tagless = "Tags wirken nur auf Arten, die Tags tragen. Ausgelassen werden dann: "
        + string.Join(", ", SearchCatalog.Categories.Where(c => !c.Has(SearchTraits.Tagged)).Select(c => c.Plural)) + ".";

    /// <summary>What a saved search asks for.</summary>
    public static string Asks(SavedSearch saved)
    {
        if (SavedSearchRules.Parse(saved.SearchParameterJson) is not { } asked)
        {
            return "Diese Suche lässt sich nicht mehr lesen.";
        }
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(asked.Text))
        {
            parts.Add($"„{asked.Text.Trim()}“");
        }
        if (asked.TagIds.Count > 0)
        {
            parts.Add(asked.TagIds.Count == 1 ? "ein Tag" : $"{NumberWords.Of(asked.TagIds.Count)} Tags");
        }
        if (SavedSearchRules.FacetOf(asked) is { } facet)
        {
            parts.Add($"nur {SearchCatalog.Plural(facet)}");
        }
        if (asked.Fuzzy)
        {
            parts.Add("Smart-Suche");
        }
        if (asked.MaxMode)
        {
            parts.Add("Deep-Scan");
        }
        if (asked.IncludeArchived)
        {
            parts.Add("mit Archiv");
        }
        return parts.Count == 0 ? "Alles." : string.Join(", ", parts);
    }

    /// <summary>Hits a watch reported that the owner has not seen.</summary>
    public static int Waiting(SavedSearch saved) => SavedSearchRules.ReadKeys(saved.UnseenHitsJson).Count;

    /// <summary>The word at the end of a saved search; null when there is nothing to say.</summary>
    public static string? Mark(SavedSearch saved)
        => Waiting(saved) switch
        {
            1 => "einer neu",
            > 1 and var waiting => $"{NumberWords.Of(waiting)} neu",
            _ => saved.IsWatched ? "wird überwacht" : null,
        };

    /// <summary>How a watch stands; null without one.</summary>
    public static string? Watch(SavedSearch saved)
        => !saved.IsWatched ? null
            : saved.LastCheckedAt is not { } at ? "Wartet auf den ersten Lauf."
            : $"Zuletzt geprüft {MonthWords.Moment(at)}." + (saved.LastRunIncomplete ? " Die Zeit reichte nicht für alle Arten." : string.Empty);
}
