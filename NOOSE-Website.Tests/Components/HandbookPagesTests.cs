using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Handbook;
using NOOSE_Website.Data.Entities.Handbook;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Handbook;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Handbook;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The handbook lists chapters and articles beside every page of it; only its editors see withdrawn ones.</summary>
public sealed class HandbookPagesTests
{
    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();

    private static HandbookArticleCard Card(string slug, string title, string chapter, string chapterTitle)
        => new(slug, slug, title, $"Kurz zu {title}", chapter, chapterTitle);

    private static readonly List<HandbookChapterView> Chapters =
    [
        new("k1", "anfang", "Anfang", "Wie du anfängst.", null, [Card("profil", "Dein Profil", "anfang", "Anfang"), Card("suche", "Suchen", "anfang", "Anfang")]),
        new("k2", "akten", "Akten", "Akten führen.", null, [Card("person", "Eine Person", "akten", "Akten")]),
        new("k3", "leer", "Leer", null, null, []),
    ];

    private static readonly GlossaryTermView Term = new("g1", "Codename", "Deckname", "Der Name, unter dem dich alle sehen.", null, "profil", "Dein Profil");

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IHandbookService Handbook { get; } = Substitute.For<IHandbookService>();
        public ShellPageState Shell { get; } = new();

        public Stage(params string[] policies)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.ComponentFactories.AddStub<RichHtml>(p => p.Get(r => r.Html) ?? string.Empty);
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Handbook);
            Context.Services.AddSingleton(Substitute.For<INavPreferencesService>());
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.AddAuthorization().SetAuthorized("me").SetPolicies(policies);
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Handbook.GetChaptersAsync(Arg.Any<CancellationToken>()).Returns(_ => [.. Chapters]);
            Handbook.GetGlossaryAsync(Arg.Any<CancellationToken>()).Returns(_ => [Term]);
            Handbook.GetArticleAsync("suche", Arg.Any<CancellationToken>()).Returns(new HandbookArticleView(
                "suche", "suche", "Suchen", "So findest du etwas.", "<h2>Bevor du suchst</h2>", "<p>Im Spiel</p>", null, "anfang", "Anfang",
                [new HandbookStepView(1, null, "Öffnen", "Drück die Tasten."), new HandbookStepView(2, null, "Tippen", "Schreib den Namen.")]));
        }

        private NavigationManager Nav => Context.Services.GetRequiredService<NavigationManager>();

        public IRenderedComponent<Handbook> Open(string address, ClaimsPrincipal? user = null)
        {
            Nav.NavigateTo(address);
            var page = Context.Render<Handbook>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user ?? Agent)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-busy='true']")), TimeSpan.FromSeconds(10));
            return page;
        }

        public IRenderedComponent<HandbookArticlePage> Article(string slug) => Context.Render<HandbookArticlePage>(p => p
            .Add(a => a.Slug, slug)
            .AddCascadingValue(Task.FromResult(new AuthenticationState(Agent)))
            .AddCascadingValue(Shell));

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    [Theory]
    [InlineData("/handbuch", "Wobei brauchst du Hilfe?", "Überblick", null)]
    [InlineData("/handbuch?tab=akten", "Akten", null, "Akten")]
    [InlineData("/handbuch?tab=glossar", "Was bedeutet das Wort?", "Glossar", null)]
    [InlineData("/handbuch?suche=codename", "Was suchst du?", "Überblick", null)]
    public async Task Every_page_lists_all_chapters_and_articles(string address, string heading, string? marked, string? open)
    {
        await using var stage = new Stage();

        var page = stage.Open(address);
        var side = stage.Context.Render(stage.Shell.Side!);

        Assert.Equal(heading, page.Find("h1").TextContent);
        Assert.Equal(["Anfang", "Akten", "Leer"], side.FindAll("summary").Select(s => s.TextContent));
        Assert.Equal(["/handbuch/profil", "/handbuch/suche", "/handbuch/person", "/handbuch?tab=leer"],
            side.FindAll("details a").Select(a => a.GetAttribute("href")));
        Assert.Equal(marked, side.FindAll("[aria-current='page']").Select(a => a.TextContent.Trim()).SingleOrDefault());
        Assert.Equal(open, side.FindAll("details[open] summary").Select(s => s.TextContent).SingleOrDefault());
    }

    [Fact]
    public async Task An_open_article_is_marked_and_leads_on()
    {
        await using var stage = new Stage();

        var page = stage.Article("suche");
        var side = stage.Context.Render(stage.Shell.Side!);

        Assert.Equal("Suchen", page.Find("h1").TextContent);
        Assert.Equal("Suchen", side.FindAll("[aria-current='page']").Select(a => a.TextContent.Trim()).SingleOrDefault());
        Assert.Equal("Anfang", side.Find("details[open] summary").TextContent);
        Assert.Equal(["Öffnen", "Tippen"], page.FindAll(".schrittfolge h3").Select(h => h.TextContent));
        Assert.Contains("Im Spiel", page.Find(".rollenspiel").TextContent, StringComparison.Ordinal);
        Assert.Equal("/handbuch/profil", page.Find("a[rel='prev']").GetAttribute("href"));
        Assert.Equal("/handbuch/person", page.Find("a[rel='next']").GetAttribute("href"));
        Assert.Equal("/handbuch?tab=anfang", page.Find("a.zurueck").GetAttribute("href"));
    }

    [Fact]
    public async Task An_unknown_article_still_has_the_list()
    {
        await using var stage = new Stage();

        var page = stage.Article("gibt-es-nicht");

        Assert.Equal("Diesen Artikel gibt es nicht", page.Find("h1").TextContent);
        Assert.Equal(3, stage.Context.Render(stage.Shell.Side!).FindAll("summary").Count);
    }

    [Fact]
    public async Task The_search_finds_articles_and_a_term_by_its_other_name()
    {
        await using var stage = new Stage();

        Assert.Equal("Eine Person", stage.Open("/handbuch?suche=person").Find(".eintraege .t").TextContent);
        Assert.Equal("Codename", stage.Open("/handbuch?suche=deckname").Find(".begriffe dt").TextContent.Trim());
    }

    [Fact]
    public async Task A_link_to_the_same_place_ends_the_search()
    {
        await using var stage = new Stage();
        var page = stage.Open("/handbuch");
        await page.Find("#q").InputAsync(new ChangeEventArgs { Value = "person" });
        Assert.Equal("Was suchst du?", page.Find("h1").TextContent);

        await page.InvokeAsync(() => stage.Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/handbuch"));

        page.WaitForAssertion(() => Assert.Equal("Wobei brauchst du Hilfe?", page.Find("h1").TextContent));
    }

    [Fact]
    public async Task Only_editors_see_withdrawn_chapters_and_the_tools()
    {
        await using var agent = new Stage();
        await using var editor = new Stage(Policies.HrbOrLeadershipWrite);
        var hr = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Trainee).AsHrb().Build();
        editor.Handbook.GetAllChaptersAsync(Arg.Any<CancellationToken>()).Returns(
            [new HandbookChapter { Id = "k1", Slug = "anfang", Title = "Anfang", IsVisible = true }, new HandbookChapter { Id = "k9", Slug = "alt", Title = "Alt", IsVisible = false }]);
        editor.Handbook.GetAllArticlesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(
            [new HandbookArticle { Id = "a9", ChapterId = "k9", Slug = "alter", Title = "Alter Artikel", IsVisible = false }]);
        editor.Handbook.GetAllTermsAsync(Arg.Any<CancellationToken>()).Returns(_ => [Term]);

        var read = agent.Open("/handbuch");
        var edit = editor.Open("/handbuch", hr);

        Assert.DoesNotContain("Neuer Artikel", read.Markup, StringComparison.Ordinal);
        Assert.Contains("Neuer Artikel", edit.Markup, StringComparison.Ordinal);
        Assert.Contains("Alt (ausgeblendet)", editor.Context.Render(editor.Shell.Side!).Markup, StringComparison.Ordinal);
        Assert.Contains("Alter Artikel (ausgeblendet)", editor.Context.Render(editor.Shell.Side!).Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("ausgeblendet", agent.Context.Render(agent.Shell.Side!).Markup, StringComparison.Ordinal);
    }
}
