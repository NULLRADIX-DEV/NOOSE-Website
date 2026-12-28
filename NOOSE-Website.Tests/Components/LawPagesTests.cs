using System.Security.Claims;
using System.Text.RegularExpressions;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Laws.Nr;
using NOOSE_Website.Components.Pages.Laws;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>Shelf and book: the links behind the picture, every old address, what each viewer may do.</summary>
public sealed class LawPagesTests
{
    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Lead = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Demo = ClaimsPrincipalBuilder.Agent(DemoIdentity.AgentId).WithRank(Rank.Director).AsDemo().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build();

    private static readonly LawBookSummary Book = new("b", "StGB", "Strafgesetzbuch", null, 1, 3) { Sections = ["I. Leben", "II. Eigentum"] };

    private static List<Law> Paragraphs() =>
    [
        new() { Id = "p1", LawBook = "StGB", Paragraph = "§ 1", Title = "Mord", Section = "I. Leben", Text = "<p>Wer tötet …</p>" },
        new() { Id = "p2", LawBook = "StGB", Paragraph = "§ 2", Title = "Diebstahl", Section = "II. Eigentum", Text = "<p>Wer <b>stiehlt</b> …</p>", Sentence = "Geldstrafe" },
        new() { Id = "p3", LawBook = "StGB", Paragraph = "§ 3", Title = "Raub", Section = "II. Eigentum", Text = "<p>Wer raubt …</p>" },
    ];

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public ILawService Laws { get; } = Substitute.For<ILawService>();
        public IMentionService Mentions { get; } = Substitute.For<IMentionService>();
        public ILinkService Links { get; } = Substitute.For<ILinkService>();
        public ShellPageState Shell { get; } = new();

        public Stage(params string[] policies)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Laws);
            Context.Services.AddSingleton(Mentions);
            Context.Services.AddSingleton(Links);
            Context.Services.AddSingleton(Substitute.For<INavPreferencesService>());
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.AddAuthorization().SetAuthorized("me").SetPolicies(policies);
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Laws.GetBooksAsync(Arg.Any<CancellationToken>(), Arg.Any<PartnerAgency?>(), Arg.Any<string?>()).Returns(_ => [Book]);
            Laws.GetListAsync(Arg.Any<CancellationToken>(), Arg.Any<PartnerAgency?>(), Arg.Any<string?>()).Returns(_ => Paragraphs());
            Laws.GetBookAsync("StGB", Arg.Any<CancellationToken>(), Arg.Any<PartnerAgency?>(), Arg.Any<string?>()).Returns(_ => new LawBookContent(Book, Paragraphs()));
            Laws.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<PartnerAgency?>(), Arg.Any<string?>())
                .Returns(call => Paragraphs().FirstOrDefault(p => p.Id == call.ArgAt<string>(0)));
            Mentions.ResolveHtmlManyAsync(Arg.Any<IReadOnlyList<string?>>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
                .Returns(call => call.Arg<IReadOnlyList<string?>>().Select(h => h ?? string.Empty).ToList());
        }

        public NavigationManager Nav => Context.Services.GetRequiredService<NavigationManager>();

        public IRenderedComponent<LawsList> Shelf(ClaimsPrincipal user, string address = "/gesetze")
        {
            Nav.NavigateTo(address);
            return Context.Render<LawsList>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
        }

        public IRenderedComponent<LawBookView> Open(ClaimsPrincipal user, string? book = null, string? id = null)
            => Context.Render<LawBookView>(p => p
                .Add(c => c.Abbreviation, book)
                .Add(c => c.Id, id)
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    [Fact]
    public async Task Every_book_is_a_link_that_says_what_it_is_about()
    {
        await using var stage = new Stage();

        var link = stage.Shelf(Agent).Find(".regal a[data-buch]");

        Assert.Equal("/gesetze/buch/StGB", link.GetAttribute("href"));
        Assert.Equal("3", link.GetAttribute("data-zahl"));
        Assert.Equal("StGB", link.QuerySelector(".n")!.TextContent);
        Assert.Equal("Kapitel: Leben und Eigentum.", link.QuerySelector(".s")!.TextContent);
        Assert.False(link.HasAttribute("data-treffer"));
    }

    [Fact]
    public async Task The_shelf_reads_no_law_until_somebody_searches()
    {
        await using var stage = new Stage();
        var page = stage.Shelf(Agent);
        await stage.Laws.DidNotReceiveWithAnyArgs().GetListAsync(default, default, default);

        await page.Find("#q").InputAsync(new ChangeEventArgs { Value = "stiehlt" });
        page.WaitForAssertion(() => Assert.Equal("1 Treffer", page.Find(".regalfunde .kern").TextContent), TimeSpan.FromSeconds(10));
        await page.Find("#q").InputAsync(new ChangeEventArgs { Value = "wer" });
        page.WaitForAssertion(() => Assert.Equal("3 Treffer", page.Find(".regalfunde .kern").TextContent), TimeSpan.FromSeconds(10));

        Assert.Equal("/gesetze/buch/StGB?p=p1&q=wer", page.Find(".regalfunde a").GetAttribute("href"));
        Assert.Equal("3", page.Find(".regal a").GetAttribute("data-treffer"));
        await stage.Laws.ReceivedWithAnyArgs(1).GetListAsync(default, default, default);
    }

    [Fact]
    public async Task A_link_to_the_shelf_ends_the_search()
    {
        await using var stage = new Stage();
        var page = stage.Shelf(Agent);
        await page.Find("#q").InputAsync(new ChangeEventArgs { Value = "wer" });
        page.WaitForAssertion(() => Assert.Single(page.FindAll(".regalfunde")), TimeSpan.FromSeconds(10));

        await page.InvokeAsync(() => stage.Nav.NavigateTo("/gesetze"));

        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".regalfunde")));
        Assert.Equal(string.Empty, page.Find("#q").GetAttribute("value") ?? string.Empty);
    }

    [Fact]
    public async Task The_book_holds_every_paragraph_once_in_order_with_contents_and_chapters()
    {
        await using var stage = new Stage();

        var page = stage.Open(Agent, "StGB");

        Assert.Equal(["p1", "p2", "p3"], page.FindAll(".fluss > .para").Select(p => p.GetAttribute("data-p")));
        Assert.Equal(["p1", "p2", "p3"], page.FindAll(".verzeichnis a").Select(a => a.GetAttribute("data-ziel")));
        Assert.Equal(["I. Leben", "II. Eigentum"], page.FindAll(".para .teil").Select(t => t.TextContent));
        Assert.Contains("<b>stiehlt</b>", page.FindAll(".para .dokument-html")[1].InnerHtml, StringComparison.Ordinal);
        Assert.Contains("Geldstrafe", page.Find(".folge").TextContent, StringComparison.Ordinal);
        // one read of this book, never of all laws
        await stage.Laws.ReceivedWithAnyArgs(1).GetBookAsync(default!, default, default, default);
        await stage.Laws.DidNotReceiveWithAnyArgs().GetListAsync(default, default, default);
        await stage.Mentions.ReceivedWithAnyArgs(1).ResolveHtmlManyAsync(default!, default, default);

        var side = stage.Context.Render(stage.Shell.Side!);
        Assert.Equal(["Inhalt", "I. Leben", "II. Eigentum"], side.FindAll("a").Select(a => a.TextContent));
        Assert.Equal(["", "p1", "p2"], side.FindAll("a").Select(a => a.GetAttribute("data-abschnitt")));
    }

    [Fact]
    public async Task The_old_address_of_a_paragraph_opens_its_book_there()
    {
        await using var stage = new Stage();

        var page = stage.Open(Agent, id: "p2");

        var book = page.Find(".buch");
        Assert.Equal("p2", book.GetAttribute("data-p"));
        Assert.Equal("/gesetze/buch/StGB", book.GetAttribute("data-adresse"));
        Assert.Equal(3, page.FindAll(".para").Count);
        // on to another paragraph of the open book: nothing is read again
        page.Render(p => p.Add(c => c.Id, "p3"));
        Assert.Equal("p3", page.Find(".buch").GetAttribute("data-p"));
        await stage.Laws.ReceivedWithAnyArgs(1).GetBookAsync(default!, default, default, default);
        await stage.Laws.ReceivedWithAnyArgs(1).GetAsync(default!, default, default, default);
    }

    [Theory]
    [InlineData("BtmG", null, "Dieses Gesetzbuch gibt es nicht")]
    [InlineData(null, "weg", "Diesen Paragrafen gibt es nicht")]
    public async Task What_is_gone_leads_back_to_the_shelf(string? book, string? id, string heading)
    {
        await using var stage = new Stage();

        var page = stage.Open(Agent, book, id);

        Assert.Equal(heading, page.Find("h1").TextContent);
        Assert.Equal("/gesetze", page.Find("a.knopf").GetAttribute("href"));
        Assert.Null(stage.Shell.Side);
    }

    [Fact]
    public async Task Only_leadership_with_write_access_curates()
    {
        async Task<bool> OffersAsync(ClaimsPrincipal user)
        {
            await using var stage = new Stage();
            return stage.Open(user, "StGB").Markup.Contains("Neuer Paragraf", StringComparison.Ordinal);
        }

        Assert.True(await OffersAsync(Lead));
        Assert.False(await OffersAsync(Agent));
        Assert.False(await OffersAsync(Reader));
        Assert.False(await OffersAsync(Demo));
        Assert.False(await OffersAsync(Partner));

        await using var agent = new Stage();
        await using var lead = new Stage(Policies.LeadershipWrite);
        Assert.DoesNotContain("Neues Gesetzbuch", agent.Shelf(Agent).Markup, StringComparison.Ordinal);
        Assert.Contains("Neues Gesetzbuch", lead.Shelf(Lead).Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_partner_asks_for_the_released_laws_only()
    {
        await using var stage = new Stage();

        var shelf = stage.Shelf(Partner);
        stage.Open(Partner, id: "p1");

        Assert.Equal("Welches Gesetz suchen Sie?", shelf.Find("h1").TextContent);
        await stage.Laws.Received(1).GetBooksAsync(Arg.Any<CancellationToken>(), PartnerAgency.DoJ, "me");
        await stage.Laws.Received(1).GetAsync("p1", Arg.Any<CancellationToken>(), PartnerAgency.DoJ, "me");
        await stage.Laws.Received(1).GetBookAsync("StGB", Arg.Any<CancellationToken>(), PartnerAgency.DoJ, "me");
    }

    [Fact]
    public async Task The_sheet_of_a_paragraph_shows_a_partner_no_linked_records()
    {
        await using var stage = new Stage();
        var dialog = Substitute.For<IMudDialogInstance>();
        // the dialog's frame needs its provider, the content is what counts
        stage.Context.ComponentFactories.AddStub<MudDialog>(p => p.Get(d => d.DialogContent)!);

        var sheet = stage.Context.Render<LawRecordSheet>(p => p
            .Add(s => s.Paragraph, Paragraphs()[0])
            .AddCascadingValue(dialog)
            .AddCascadingValue(Task.FromResult(new AuthenticationState(Partner))));

        Assert.DoesNotContain("Verknüpfte Akten", sheet.Markup, StringComparison.Ordinal);
        Assert.Contains("/gesetze/p1/druck", sheet.Markup, StringComparison.Ordinal);
        Assert.Empty(sheet.FindAll("button.knopf"));
        await stage.Links.DidNotReceiveWithAnyArgs().GetForRecordAsync(default!, default!, default, default);
    }

    [Fact]
    public void Books_of_the_script_and_the_page_use_the_same_names()
    {
        var page = File.ReadAllText(Source("Components", "Pages", "Laws", "LawBookView.razor"));
        var script = File.ReadAllText(Source("wwwroot", "nr", "buch.js"));
        foreach (var name in new[] { "data-blatt", "data-treffer-weg", "data-funde", "data-stand", "data-ins-regal", "data-ziel", "data-abschnitt" })
        {
            Assert.Contains(name, page, StringComparison.Ordinal);
            Assert.True(script.Contains(name, StringComparison.Ordinal) || script.Contains(Dataset(name), StringComparison.Ordinal), name);
        }
        Assert.Contains("library({", File.ReadAllText(Source("wwwroot", "nr", "buehne.js")), StringComparison.Ordinal);
    }

    // "data-treffer-weg" is dataset.trefferWeg
    private static string Dataset(string name) => "dataset." + Regex.Replace(name["data-".Length..], "-(.)", m => m.Groups[1].Value.ToUpperInvariant());

    private static string Source(params string[] parts)
        => Path.Combine([Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website")), .. parts]);

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string here = "") => here;
}
