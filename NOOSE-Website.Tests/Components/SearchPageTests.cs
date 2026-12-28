using System.Security.Claims;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Pages.Search;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Services.Usage;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The page of the search: what it asks for, what it shows and what each viewer gets.</summary>
public sealed class SearchPageTests
{
    private static readonly ClaimsPrincipal Writer = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build();

    private static readonly SearchHit Milo = new(nameof(Person), "m", "Milo Varga", string.Empty, "FIB-P-1");
    private static readonly SearchHit Note = new(nameof(Comment), "m", "Milo Varga", "Saß <b>neben</b> Varga im Wagen.", "FIB-P-1", nameof(Person));
    private static readonly SearchHit Gang = new(nameof(Faction), "f", "Vargas Leute", string.Empty, "FIB-F-1");

    private static SearchResults Results(params SearchHit[] hits)
    {
        var groups = hits.GroupBy(h => h.Category).Select(g => new SearchResultGroup(g.Key, SearchCatalog.Plural(g.Key), g.ToList())).ToList();
        return new SearchResults(groups, hits.Length, [nameof(Person), nameof(Faction), nameof(Comment)], [], 3, TimeSpan.FromSeconds(1));
    }

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public ISearchService Search { get; } = Substitute.For<ISearchService>();
        public ISavedSearchService Saved { get; } = Substitute.For<ISavedSearchService>();
        public IPersonListInsightService People { get; } = Substitute.For<IPersonListInsightService>();
        public ITagService Tags { get; } = Substitute.For<ITagService>();
        public IUsageTracker Usage { get; } = Substitute.For<IUsageTracker>();
        public ShellPageState Shell { get; } = new();

        public Stage(SearchResults? found = null, ISearchService? search = null, string[]? recent = null)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = Context.JSInterop.SetupModule(ModuleImports.Suche);
            module.Mode = JSRuntimeMode.Loose;
            module.Setup<string[]>("letzte", _ => true).SetResult(recent ?? []);
            Context.Services.AddLogging();
            Context.Services.AddSingleton(search ?? Search);
            Context.Services.AddSingleton(Saved);
            Context.Services.AddSingleton(People);
            Context.Services.AddSingleton(Tags);
            Context.Services.AddSingleton(Usage);
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.Services.AddSingleton(Substitute.For<INavPreferencesService>());
            Context.Services.AddSingleton(Substitute.For<ILinkService>());
            Context.Services.AddSingleton(Substitute.For<IWatchlistService>());
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(found ?? SearchResults.None);
            Saved.GetForAgentAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new List<SavedSearch>());
            Tags.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<Tag>());
            People.GetExtrasAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, PersonRowExtras>());
        }

        public IRenderedComponent<SearchPage> Open(ClaimsPrincipal user, string address = "/suche")
        {
            Context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
            var page = Context.Render<SearchPage>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Null(page.Find(".suchseite").GetAttribute("aria-busy")), TimeSpan.FromSeconds(10));
            return page;
        }

        /// <summary>Labels and figures of the side list.</summary>
        public List<string> Side()
            => Context.Render(Shell.Side!).FindAll("button").Select(b => string.Join(' ', b.Children.Select(c => c.TextContent.Trim()))).ToList();

        public Task PressSideAsync(string label)
            => Context.Render(Shell.Side!).FindAll("button").First(b => b.TextContent.Contains(label, StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());

        public Task AskedAsync(int times, System.Linq.Expressions.Expression<Predicate<SearchCriteria>> what)
            => Search.Received(times).SearchAsync(Arg.Is(what), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static List<string> Names(IRenderedComponent<SearchPage> page)
    {
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".zeile[data-id]")), TimeSpan.FromSeconds(10));
        return page.FindAll(".zeile[data-id] .name").Select(n => n.TextContent.Trim()).ToList();
    }

    private static Task PressAsync(IRenderedComponent<SearchPage> page, string label)
        => page.FindAll("button").Single(b => b.TextContent.Trim() == label).ClickAsync(new MouseEventArgs());

    private static async Task SearchAsync(IRenderedComponent<SearchPage> page, string text)
    {
        await page.Find("#suchfeld").InputAsync(new ChangeEventArgs { Value = text });
        await page.Find("form.suche").SubmitAsync(new EventArgs());
        page.WaitForAssertion(() => Assert.Null(page.Find(".suchseite").GetAttribute("aria-busy")), TimeSpan.FromSeconds(10));
    }

    // ---- before a search ----

    [Fact]
    public async Task Before_a_search_there_is_the_field_and_a_few_lines()
    {
        await using var stage = new Stage(recent: ["hafen", "okafor", "varga", "lager"]);
        stage.Saved.GetForAgentAsync("me", Arg.Any<CancellationToken>()).Returns(
            Enumerable.Range(0, 6).Select(i => new SavedSearch { Id = $"s{i}", AgentId = "me", Name = $"Suche {i}", SearchParameterJson = "{}" }).ToList());

        var page = stage.Open(Writer);

        page.WaitForAssertion(() => Assert.Equal(3 + 4, page.FindAll(".eintrag").Count));
        Assert.Equal("Was suchst du?", page.Find("h1").TextContent);
        Assert.Empty(page.FindAll(".zeilen"));
        Assert.Empty(stage.Search.ReceivedCalls());
        Assert.DoesNotContain(stage.Side(), s => s.StartsWith("Alle", StringComparison.Ordinal));
        stage.Context.JSInterop.VerifyFocusAsyncInvoke();

        await PressAsync(page, "Alle sechs zeigen");
        Assert.Equal(3 + 6, page.FindAll(".eintrag").Count);
    }

    [Fact]
    public async Task A_last_search_is_asked_again_with_one_press()
    {
        await using var stage = new Stage(Results(Milo), recent: ["varga"]);
        var page = stage.Open(Writer);
        page.WaitForAssertion(() => Assert.Single(page.FindAll(".eintrag")));

        await page.Find(".eintrag").ClickAsync(new MouseEventArgs());

        Assert.Equal(["Milo Varga"], Names(page));
        await stage.AskedAsync(1, c => c.Text == "varga");
    }

    // ---- the address ----

    [Fact]
    public async Task A_link_searches_once_and_the_kind_only_narrows_what_is_shown()
    {
        await using var stage = new Stage(Results(Milo, Gang, Note));

        var page = stage.Open(Writer, "/suche?q=varga&kat=Person");

        Assert.Equal(["Milo Varga"], Names(page));
        Assert.Contains("Ein Treffer unter Personen.", page.Find(".stand").TextContent);
        // no kind is filtered beforehand
        await stage.AskedAsync(1, c => c.Text == "varga" && c.Categories.Count == 0 && c.Facet == nameof(Person));
        Assert.Single(stage.Search.ReceivedCalls());
        Assert.Contains("Alle 3", stage.Side());

        await PressAsync(page, "Alle Arten zeigen");
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".zeile[data-id]").Count));
        // narrowing asks nobody
        Assert.Single(stage.Search.ReceivedCalls());
        await stage.Usage.Received(1).TrackAsync(Writer, UsageCatalog.SearchRun, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_kind_in_the_address_hides_nothing()
    {
        await using var stage = new Stage(Results(Milo, Gang));

        Assert.Equal(2, Names(stage.Open(Writer, "/suche?q=varga&kat=Geheim")).Count);
    }

    [Fact]
    public async Task A_second_link_on_the_open_page_searches_again()
    {
        await using var stage = new Stage(Results(Milo));
        var page = stage.Open(Writer, "/suche?q=varga");

        stage.Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/suche?q=okafor");

        page.WaitForAssertion(() => Assert.Equal(2, stage.Search.ReceivedCalls().Count()));
        await stage.AskedAsync(1, c => c.Text == "okafor");
    }

    [Fact]
    public async Task A_watch_report_opens_its_search_and_clears_its_marks_once()
    {
        await using var stage = new Stage(Results(Milo, Gang));
        var json = SavedSearchRules.WriteKeys([SavedSearchRules.Key(Gang)]);
        stage.Saved.GetForAgentAsync("me", Arg.Any<CancellationToken>()).Returns(
        [
            new SavedSearch { Id = "s1", AgentId = "me", Name = "Vargas", UnseenHitsJson = json, SearchParameterJson = JsonSerializer.Serialize(new SearchCriteria { Text = "varga", Fuzzy = true }) },
        ]);

        var page = stage.Open(Writer, "/suche?gespeichert=s1");

        Names(page);
        await stage.AskedAsync(1, c => c.Text == "varga" && c.Fuzzy);
        Assert.Single(page.FindAll(".zeile .alarm"));
        Assert.Contains("Einer davon ist neu", page.Find(".stand").TextContent);
        page.WaitForAssertion(() => stage.Saved.Received(1).MarkSeenAsync("s1", json, Writer, Arg.Any<CancellationToken>()));
    }

    [Fact]
    public async Task A_search_of_somebody_else_opens_the_start()
    {
        await using var stage = new Stage(Results(Milo));

        var page = stage.Open(Writer, "/suche?gespeichert=fremd");

        Assert.Empty(stage.Search.ReceivedCalls());
        Assert.Empty(page.FindAll(".zeilen"));
    }

    // ---- the rows ----

    [Fact]
    public async Task What_matched_is_marked_and_found_text_never_becomes_markup()
    {
        await using var stage = new Stage(Results(Note));

        var page = stage.Open(Writer, "/suche?q=varga");
        Names(page);

        Assert.Equal(["Varga", "Varga"], page.FindAll(".zeile mark").Select(m => m.TextContent));
        Assert.Empty(page.FindAll(".wo b b, .wo > i"));
        Assert.Contains("<b>neben</b>", page.Find(".wo").TextContent);
        Assert.StartsWith("/personen/m", page.Find(".zeile").GetAttribute("href"));
    }

    [Fact]
    public async Task The_heads_of_a_page_are_one_question_and_the_list_stands_without_them()
    {
        await using var stage = new Stage(Results(Milo, Note, Gang));
        stage.People.GetExtrasAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyDictionary<string, PersonRowExtras>>(new InvalidOperationException("kaputt")));

        Assert.Equal(3, Names(stage.Open(Writer, "/suche?q=varga")).Count);

        await stage.People.Received(1).GetExtrasAsync(Arg.Is<IReadOnlyList<string>>(ids => ids.Count == 1 && ids[0] == "m"),
            Arg.Is<ViewerScope>(s => s.MeId == "me"), Arg.Any<CancellationToken>());
    }

    // ---- switches, nothing, trouble ----

    [Fact]
    public async Task Nothing_found_offers_what_helps_and_does_it()
    {
        await using var stage = new Stage(Results());
        var page = stage.Open(Writer, "/suche?q=vargha");

        Assert.Contains("Zu „vargha“ gibt es nichts.", page.Find(".kern").TextContent);
        await PressAsync(page, "Andere Schreibweisen");

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("button").Where(b => b.TextContent.Trim() == "Andere Schreibweisen")));
        await stage.AskedAsync(1, c => c.Text == "vargha" && c.Fuzzy && !c.MaxMode && !c.IncludeArchived);
        await PressAsync(page, "Alle Nebenfelder");
        await PressAsync(page, "Auch im Archiv");
        await stage.AskedAsync(1, c => c.Fuzzy && c.MaxMode && c.IncludeArchived);
        Assert.Contains(page.FindAll("button"), b => b.TextContent.Trim() == "Kürzer suchen");
    }

    [Fact]
    public async Task A_switch_before_a_search_only_waits()
    {
        await using var stage = new Stage(Results(Milo));
        var page = stage.Open(Writer);

        await stage.PressSideAsync("Deep-Scan");
        Assert.Empty(stage.Search.ReceivedCalls());

        await SearchAsync(page, "varga");
        await stage.AskedAsync(1, c => c.MaxMode);
    }

    [Fact]
    public async Task A_failed_search_says_so_and_can_be_repeated()
    {
        await using var stage = new Stage();
        stage.Search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SearchResults>(new InvalidOperationException("Zu viele Suchen auf einmal.")));
        var page = stage.Open(Writer, "/suche?q=varga");
        Assert.Contains("Zu viele Suchen auf einmal.", page.Find("[role=alert]").TextContent);

        stage.Search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Results(Milo));
        await PressAsync(page, "Noch einmal suchen");

        Assert.Equal(["Milo Varga"], Names(page));
    }

    [Fact]
    public async Task The_rest_of_a_cut_search_asks_only_for_the_missing_kinds()
    {
        await using var stage = new Stage(Results(Milo) with { Incomplete = [nameof(Faction)] });
        var page = stage.Open(Writer, "/suche?q=varga");
        stage.Search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Results(Gang));

        await PressAsync(page, "Rest nachladen");

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".zeile[data-id]").Count));
        await stage.AskedAsync(1, c => c.Categories.Count == 1 && c.Categories[0] == nameof(Faction));
    }

    // ---- picking ----

    [Fact]
    public async Task A_pick_stays_through_the_next_search_and_opens_rows_beside()
    {
        await using var stage = new Stage(Results(Milo, Note));
        var page = stage.Open(Writer, "/suche?q=varga");
        Names(page);
        Assert.Empty(page.FindAll(".auswahlzeile"));
        // the note is no record of its own
        Assert.Single(page.FindAll(".wahlpunkt"));

        await page.Find(".wahlpunkt input").ChangeAsync(new ChangeEventArgs { Value = true });
        Assert.Equal("Einer gewählt", page.Find(".auswahlzeile summary").TextContent.Trim());
        Assert.All(page.FindAll("a.zeile"), row => Assert.Equal("_blank", row.GetAttribute("target")));

        stage.Search.SearchAsync(Arg.Any<SearchCriteria>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Results(Gang));
        await SearchAsync(page, "leute");
        Assert.Contains("steht nicht in dieser Trefferliste", page.Find(".auswahlzeile").TextContent);

        await PressAsync(page, "Auswahl aufheben");
        Assert.Empty(page.FindAll(".auswahlzeile"));
    }

    // ---- who sees what ----

    [Fact]
    public async Task Who_only_reads_picks_and_stores_nothing()
    {
        await using var stage = new Stage(Results(Milo));
        stage.Saved.GetForAgentAsync("me", Arg.Any<CancellationToken>()).Returns([new SavedSearch { Id = "s1", AgentId = "me", Name = "Hafen", SearchParameterJson = "{}" }]);
        var start = stage.Open(Reader);
        Assert.Single(start.FindAll(".eintrag"));
        Assert.Empty(start.FindAll(".eintraege .menu"));

        await SearchAsync(start, "varga");
        Names(start);

        Assert.Empty(start.FindAll(".wahlpunkt"));
        Assert.DoesNotContain(start.FindAll("button"), b => b.TextContent.Trim() == "Suche speichern");
    }

    [Fact]
    public async Task A_partner_hears_nothing_of_the_tags()
    {
        await using var stage = new Stage(Results(Milo));

        stage.Open(Partner, "/suche?q=varga");

        await stage.Tags.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
        Assert.DoesNotContain(stage.Side(), s => s.StartsWith("Tags", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_record_the_viewer_may_not_see_leaves_neither_name_nor_count(bool partner)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Otto Offen"));
            db.People.Add(Seed.Person("p2", "Otto Geheim", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.Factions.Add(Seed.Faction("f1", "Otto-Bund", f => f.SecrecyLevel = DocumentClassification.Leadership));
            if (partner)
            {
                db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "p1", Agency = PartnerAgency.DoJ });
            }
            await db.SaveChangesAsync();
        }
        await using var stage = new Stage(search: SearchTestHost.NewService(ctx));

        var page = stage.Open(partner ? Partner : ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Trainee).Build(), "/suche?q=Otto");

        Assert.Equal(["Otto Offen"], Names(page));
        Assert.Equal("Ein Treffer unter Personen.", page.Find(".stand").TextContent.Trim());
        Assert.Contains("Alle 1", stage.Side());
        Assert.DoesNotContain(stage.Side(), s => s.Contains("Fraktionen", StringComparison.Ordinal));
        Assert.DoesNotContain("Geheim", page.Markup);
        Assert.DoesNotContain("Otto-Bund", page.Markup);
    }
}
