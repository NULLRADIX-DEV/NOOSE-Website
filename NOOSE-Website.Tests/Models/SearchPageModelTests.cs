using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Search;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the search page says and draws, from what the search returned and nothing else.</summary>
public sealed class SearchPageModelTests
{
    private static readonly HashSet<string> NoneNew = [];

    private static readonly SearchHit Milo = new(nameof(Person), "m", "Milo Varga", string.Empty, "FIB-P-1");
    private static readonly SearchHit Note = new(nameof(Comment), "m", "Milo Varga", "Saß neben Varga auf dem Beifahrersitz.", "FIB-P-1", nameof(Person));
    private static readonly SearchHit Gang = new(nameof(Faction), "f", "Vargas Leute", string.Empty, "FIB-F-1");
    private static readonly SearchHit Kept = new(nameof(SavedSearch), "s", "Varga", string.Empty, string.Empty);
    private static readonly SearchHit Change = new(nameof(AuditLog), "a", "Varga", string.Empty, string.Empty)
    {
        Actor = "Falke", Timestamp = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
    };

    private static SearchResultGroup Group(string category, params SearchHit[] hits) => new(category, SearchCatalog.Plural(category), [.. hits]);

    private static SearchResults Results(params SearchResultGroup[] groups)
        => new(groups, groups.Sum(g => g.Hit.Count), groups.Select(g => g.Category).ToList(), [], 52, TimeSpan.FromSeconds(1.24));

    private static readonly SearchResults Mixed = Results(Group(nameof(Person), Milo), Group(nameof(Faction), Gang), Group(nameof(Comment), Note),
        Group(nameof(SavedSearch), Kept), Group(nameof(AuditLog), Change));

    private static string Folder([CallerFilePath] string here = "")
        => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr");

    private static JsonElement Drawn(Scene scene)
    {
        using var document = JsonDocument.Parse(scene.ToAttribute());
        return document.RootElement.Clone();
    }

    // ---- order ----

    [Fact]
    public void The_best_hit_stands_first_whatever_its_kind()
    {
        var lines = SearchLines.Of(Mixed, null, "varga", NoneNew);

        Assert.Equal([nameof(Faction), nameof(Person), nameof(SavedSearch), nameof(AuditLog), nameof(Comment)], lines.Select(l => l.Hit.Category));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Without_a_text_the_order_of_the_search_stays(string? query)
        => Assert.Equal(Mixed.Groups.Select(g => g.Category), SearchLines.Of(Mixed, null, query, NoneNew).Select(l => l.Hit.Category));

    [Fact]
    public void One_kind_shows_its_hits_alone_and_in_their_own_order()
    {
        var weak = Milo with { TargetId = "w", Title = "Wanda Vargas" };

        var lines = SearchLines.Of(Results(Group(nameof(Person), weak, Milo), Group(nameof(Faction), Gang)), nameof(Person), "Milo Varga", NoneNew);

        Assert.Equal(["Wanda Vargas", "Milo Varga"], lines.Select(l => l.Hit.Title));
    }

    [Fact]
    public void The_kinds_stand_by_their_number_of_hits()
        => Assert.Equal([nameof(Faction), nameof(Person)],
            SearchLines.Kinds(Results(Group(nameof(Person), Milo), Group(nameof(Faction), Gang, Gang with { TargetId = "g" }))).Select(k => k.Category));

    // ---- lines ----

    [Fact]
    public void Two_equal_notes_on_one_record_stay_two_lines()
    {
        var ids = SearchLines.Of(Results(Group(nameof(Comment), Note, Note)), null, "varga", NoneNew).Select(l => l.Id).ToList();

        Assert.Equal(2, ids.Distinct().Count());
    }

    [Fact]
    public void Only_records_can_be_picked_and_a_line_without_a_page_says_so()
    {
        var lines = SearchLines.Of(Mixed, null, "varga", NoneNew).ToDictionary(l => l.Hit.Category);

        Assert.True(lines[nameof(Person)].Pickable);
        Assert.False(lines[nameof(Comment)].Pickable);
        Assert.False(lines[nameof(AuditLog)].Pickable);
        Assert.Null(lines[nameof(AuditLog)].Href);
        Assert.Contains("keine eigene Seite", lines[nameof(AuditLog)].View(null).Preview.Hint);
        Assert.StartsWith("/personen/m", lines[nameof(Comment)].Href);
    }

    [Fact]
    public void A_line_says_its_kind_its_place_and_its_time()
    {
        var lines = SearchLines.Of(Mixed, null, "varga", new HashSet<string> { SavedSearchRules.Key(Note) }).ToDictionary(l => l.Hit.Category);

        var note = lines[nameof(Comment)].View(null);
        Assert.Equal("Notiz", note.Level!.Word);
        Assert.Equal("Person FIB-P-1", note.Side);
        Assert.Equal("Neu", note.Status);
        Assert.True(note.StatusUrgent);
        var change = lines[nameof(AuditLog)].View(null);
        Assert.Equal("Falke", change.Side);
        Assert.Equal(MonthWords.Moment(Change.Timestamp!.Value), change.Status);
        Assert.False(change.StatusUrgent);
    }

    [Fact]
    public void A_snippet_is_not_said_twice_under_the_row()
    {
        var lines = SearchLines.Of(Mixed, null, "varga", NoneNew).ToDictionary(l => l.Hit.Category);

        Assert.Equal(string.Empty, lines[nameof(Comment)].View(null).Short);
        Assert.Null(lines[nameof(Person)].View(null).Short);
    }

    [Fact]
    public void The_head_stands_for_a_person_and_for_a_note_on_one()
    {
        var look = new PersonRowExtras("Fährt nachts.", null, null, null, false, null, new PersonLook { Hair = HairStyle.Short });
        var lines = SearchLines.Of(Mixed, null, "varga", NoneNew).ToDictionary(l => l.Hit.Category);

        Assert.Equal("m", lines[nameof(Person)].PersonId);
        Assert.Equal("m", lines[nameof(Comment)].PersonId);
        Assert.Null(lines[nameof(Faction)].PersonId);
        Assert.Equal("profil", lines[nameof(Person)].View(look).Scene.Kind);
        Assert.Equal("Fährt nachts.", lines[nameof(Person)].View(look).Preview.Summary);
        // the note says its own words, not the record's
        Assert.Equal(Note.Snippet, lines[nameof(Comment)].View(look).Preview.Summary);
    }

    [Fact]
    public void Searching_the_rest_adds_the_kinds_that_were_cut_off()
    {
        var first = Results(Group(nameof(Person), Milo)) with { Incomplete = [nameof(Faction), nameof(Comment)] };
        var later = Results(Group(nameof(Faction), Gang)) with { Incomplete = [nameof(Comment)] };

        var whole = SearchLines.Completed(first, later);

        Assert.Equal([nameof(Person), nameof(Faction)], whole.Groups.Select(g => g.Category));
        Assert.Equal(2, whole.Total);
        Assert.Equal([nameof(Comment)], whole.Incomplete);
    }

    // ---- sentences ----

    [Fact]
    public void The_sentence_counts_only_what_came_back()
    {
        Assert.Equal("Fünf Treffer in fünf Arten von Einträgen.", SearchWords.Found(Mixed, null, 0));
        Assert.Equal("Ein Treffer unter Personen.", SearchWords.Found(Mixed, nameof(Person), 0));
        Assert.EndsWith("Einer davon ist neu seit deinem letzten Blick.", SearchWords.Found(Mixed, null, 1));
        Assert.EndsWith("Zwei davon sind neu seit deinem letzten Blick.", SearchWords.Found(Mixed, null, 2));
    }

    [Fact]
    public void A_cut_list_does_not_pretend_to_be_whole()
    {
        var capped = Results(Group(nameof(Person), Milo) with { Capped = true }, Group(nameof(Faction), Gang));

        Assert.StartsWith("Mindestens ", SearchWords.Found(capped, null, 0));
        Assert.StartsWith("Die ersten ", SearchWords.Found(capped, nameof(Person), 0));
        Assert.StartsWith("Ein Treffer", SearchWords.Found(capped, nameof(Faction), 0));
    }

    [Fact]
    public void Nothing_found_names_what_was_looked_through_and_never_what_is_hidden()
    {
        var nothing = SearchResults.None with { Searched = [nameof(Person), nameof(Faction)], VisibleCategories = 2 };

        Assert.Equal("Zu „Mirko“ gibt es nichts. Durchsucht wurden zwei Arten von Einträgen, alles, was du sehen darfst.", SearchWords.Nothing(" Mirko ", nothing));
        Assert.StartsWith("Dazu gibt es nichts.", SearchWords.Nothing(null, nothing));
    }

    [Fact]
    public void An_unfinished_search_names_the_kinds_it_did_not_reach()
    {
        Assert.Null(SearchWords.Unfinished(Mixed));
        Assert.StartsWith("Die Zeit reichte nicht für Notizen.", SearchWords.Unfinished(Mixed with { Incomplete = [nameof(Comment)] }));

        var many = SearchCatalog.Categories.Take(8).Select(c => c.Clr).ToList();
        Assert.Contains("vier weitere Arten", SearchWords.Unfinished(Mixed with { Incomplete = many }));
    }

    [Fact]
    public void The_explanation_keeps_that_nothing_is_filtered_beforehand()
    {
        var partner = SearchWords.How(null, tags: false);

        Assert.Contains(partner, s => s.StartsWith("Es gibt keine Vorfilter.", StringComparison.Ordinal));
        // a partner has no tags to choose
        Assert.DoesNotContain(SearchWords.Tagless, partner);
        Assert.Contains(SearchWords.Tagless, SearchWords.How(null, tags: true));
        Assert.Equal("Zuletzt: 5 von 52 Arten durchsucht, in 1,2 Sekunden.", SearchWords.How(Mixed, tags: true)[^1]);
    }

    [Fact]
    public void A_saved_search_says_what_it_asks_and_how_it_is_watched()
    {
        var saved = new SavedSearch
        {
            Name = "Hafen", IsWatched = true, UnseenHitsJson = SavedSearchRules.WriteKeys(["a", "b"]),
            SearchParameterJson = JsonSerializer.Serialize(new SearchCriteria { Text = "Hafen", Facet = nameof(Person), Fuzzy = true, IncludeArchived = true }),
        };

        Assert.Equal("„Hafen“, nur Personen, Smart-Suche, mit Archiv", SearchWords.Asks(saved));
        Assert.Equal("zwei neu", SearchWords.Mark(saved));
        Assert.Equal("Wartet auf den ersten Lauf.", SearchWords.Watch(saved));
        Assert.Null(SearchWords.Watch(new SavedSearch()));
        Assert.Null(SearchWords.Mark(new SavedSearch()));
        Assert.Equal("Diese Suche lässt sich nicht mehr lesen.", SearchWords.Asks(new SavedSearch { SearchParameterJson = "{" }));
    }

    // ---- drawings ----

    [Fact]
    public void The_script_knows_every_picture()
    {
        var script = File.ReadAllText(Path.Combine(Folder(), "such-bilder.js"));
        var known = Regex.Match(script, @"export const SUCHE = \{(?<names>[^}]*)\}").Groups["names"].Value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Concat(Regex.Matches(File.ReadAllText(Path.Combine(Folder(), "fibi-bilder.js")), @"(\w+): step\('").Select(m => m.Groups[1].Value));

        Assert.Equal(SearchScenes.Pictures.Order(StringComparer.Ordinal), known.Order(StringComparer.Ordinal));
        Assert.Contains("...SUCHE", File.ReadAllText(Path.Combine(Folder(), "buehne.js")));
        Assert.Contains("...FIBI", File.ReadAllText(Path.Combine(Folder(), "buehne.js")));
    }

    [Fact]
    public void Every_kind_of_the_catalog_has_a_picture_of_its_own()
        => Assert.All(SearchCatalog.Categories, kind =>
        {
            var drawn = Drawn(SearchScenes.Of(kind.Clr, "Name"));
            // only a person without a look is a question
            Assert.Equal(kind.Clr == nameof(Person), drawn.GetProperty("kind").GetString() == "frage");
        });

    [Fact]
    public void Long_or_empty_words_never_break_the_drawing()
    {
        Assert.Equal("lupe", SearchScenes.Seeking("  ").Kind);

        var word = Drawn(SearchScenes.Scattered(new string('a', SearchScenes.WordLimit - 1) + "\U0001F600 b")).GetProperty("data").GetProperty("wort").GetString()!;
        Assert.Equal(new string('a', SearchScenes.WordLimit - 1) + "…", word);
        Assert.Equal("Milo Varga", Drawn(SearchScenes.Seeking(" Milo \n Varga ")).GetProperty("data").GetProperty("wort").GetString());
    }

    [Fact]
    public void At_work_every_step_has_a_picture_and_names_no_more_records_than_fit()
    {
        var data = Drawn(SearchScenes.Working(FibiPhase.Reading, 3, [new string('a', 90), "B", "C", "D", "E"])).GetProperty("data");

        Assert.Equal(["" + new string('a', 40) + "…", "B", "C"], data.GetProperty("namen").EnumerateArray().Select(n => n.GetString()));
        Assert.Equal(3, data.GetProperty("takt").GetInt32());
        var drawn = Enum.GetValues<FibiPhase>().Select(p => Drawn(SearchScenes.Working(p, 0, [])).GetProperty("data").GetProperty("bild").GetString()!).ToList();
        Assert.Equal(4, drawn.Distinct().Count());
        Assert.Subset(SearchScenes.Pictures.ToHashSet(), drawn.ToHashSet());
    }

    [Theory]
    [InlineData("FIBI arbeitet …", 0, FibiPhase.Thinking)]
    [InlineData("FIBI durchsucht die Akten …", 0, FibiPhase.Searching)]
    [InlineData("FIBI verfolgt Verbindungen …", 3, FibiPhase.Searching)]
    [InlineData("FIBI liest eine Akte …", 1, FibiPhase.Reading)]
    [InlineData("FIBI hat Person Milo Varga gelesen.", 2, FibiPhase.Reading)]
    [InlineData("FIBI bereitet eine Aufgabe vor …", 0, FibiPhase.Writing)]
    [InlineData("FIBI liest eine Akte …", 4, FibiPhase.Thinking)]
    [InlineData("FIBI hat Person Milo Varga gelesen.", 9, FibiPhase.Writing)]
    public void The_picture_follows_the_last_step(string step, int quiet, FibiPhase phase) => Assert.Equal(phase, FibiWords.Phase(step, quiet));

    [Fact]
    public void Only_records_the_steps_name_are_shown_the_newest_first()
        => Assert.Equal(["Fraktion Hafenring", "Person Milo Varga"], FibiWords.Read(
            ["FIBI arbeitet …", "FIBI liest eine Akte …", "FIBI hat Person Milo Varga gelesen.", "FIBI hat Fraktion Hafenring gelesen.", "FIBI hat Fraktion Hafenring gelesen."]));
}
