using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Documents;
using NOOSE_Website.Components.Pages.Regulation;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Regulation;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>A document and the service regulation show each reader what the services gave him.</summary>
public sealed class ReadingPagesTests
{
    private const string SectionId = "22222222bbbb";

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Leader = ClaimsPrincipalBuilder.Agent("boss").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Supervision = ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("lspd").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static RegulationParagraphRow Row(string id, bool open = false, bool edit = false, bool repealed = false)
        => new(id, SectionId, $"Regel {id}", RegulationAudience.Bureau, 3, 1, 3, $"<p>Wortlaut {id} zum Funk</p>", new DateOnly(2026, 11, 1),
            new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), 3, open, repealed, null, null, edit);

    private static RegulationDocument Regulation(bool open = true, bool manage = false) => new(
        [
            new("11111111aaaa", null, "Vorwort", true, [Row("p1")]),
            new(SectionId, 1, "Im Dienst", false, [Row("p2", open, manage), Row("p3", edit: manage)]),
        ],
        [Row("alt", repealed: true)], new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), manage, manage);

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IDocumentService Documents { get; } = Substitute.For<IDocumentService>();
        public IDocumentAccessService Access { get; } = Substitute.For<IDocumentAccessService>();
        public ITagService Tags { get; } = Substitute.For<ITagService>();
        public IRegulationService Rules { get; } = Substitute.For<IRegulationService>();
        public ShellPageState Shell { get; } = new();

        public Stage(params string[] policies)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule(ModuleImports.TextSearch).Mode = JSRuntimeMode.Loose;
            Context.ComponentFactories.AddStub<RichHtml>(p => p.Get(r => r.Html) ?? string.Empty);
            Context.ComponentFactories.AddStub<PartnerShareButton>();
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Documents);
            Context.Services.AddSingleton(Access);
            Context.Services.AddSingleton(Tags);
            Context.Services.AddSingleton(Rules);
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.AddAuthorization().SetAuthorized("me").SetPolicies(policies);
            // locks service registration
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Rules.GetTrashAsync(Arg.Any<CancellationToken>()).Returns(_ => []);
            Tags.GetForRecordAsync(default!, default!, default).ReturnsForAnyArgs(_ => []);
            Documents.GetAttachmentsAsync(default!, default!, default).ReturnsForAnyArgs(_ => []);
        }

        private NavigationManager Nav => Context.Services.GetRequiredService<NavigationManager>();

        public IRenderedComponent<RegulationPage> Regulation(string address, ClaimsPrincipal user)
        {
            Nav.NavigateTo(address);
            var page = Context.Render<RegulationPage>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-busy='true']")), TimeSpan.FromSeconds(10));
            return page;
        }

        public IRenderedComponent<DocumentView> Document(string address, ClaimsPrincipal user)
        {
            Nav.NavigateTo(address);
            var page = Context.Render<DocumentView>(p => p
                .Add(d => d.Id, "d1")
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-busy='true']")), TimeSpan.FromSeconds(10));
            return page;
        }

        public IEnumerable<AngleSharp.Dom.IElement> Side(string selector) => Context.Render(Shell.Side!).FindAll(selector);

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    [Fact]
    public async Task The_overview_says_what_waits_and_leads_to_it()
    {
        await using var stage = new Stage(Policies.WriteAccess);
        stage.Rules.GetDocumentAsync(default!, default).ReturnsForAnyArgs(Regulation());

        var page = stage.Regulation("/dienstverordnung", Agent);

        Assert.Equal("Wie arbeiten wir?", page.Find("h1").TextContent);
        Assert.Equal("Ein Absatz wartet auf deine Kenntnisnahme.", page.Find(".kern").TextContent);
        Assert.Equal("/dienstverordnung/absatz/p2", Assert.Single(page.FindAll("#sicht a.eintrag")).GetAttribute("href"));
        Assert.Equal(["Vorwort", "1.\u00a0Im Dienst"], stage.Side("summary > span").Select(s => s.TextContent));

        stage.Rules.AcknowledgeAllAsync(default!, default!, default).ReturnsForAnyArgs(new RegulationAcknowledgeResult(1, 0));
        await page.FindAll("button").Single(b => b.TextContent == "Alle gelesen").ClickAsync(new MouseEventArgs());
        await stage.Rules.Received(1).AcknowledgeAllAsync(
            Arg.Is<IReadOnlyList<RegulationSeen>>(s => s.Count == 1 && s[0].ParagraphId == "p2" && s[0].Version == 3), Agent, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_section_opens_inside_the_whole_text_and_takes_the_version_on_show()
    {
        await using var stage = new Stage(Policies.WriteAccess);
        stage.Rules.GetDocumentAsync(default!, default).ReturnsForAnyArgs(Regulation());

        var page = stage.Regulation("/dienstverordnung?abschnitt=a-22222222", Agent);

        // one page to read on
        Assert.Equal(["Vorwort", "1.\u00a0Im Dienst"], page.FindAll(".abschnittskopf h2").Select(h => h.TextContent));
        Assert.Equal(["Regel p1", "Regel p2", "Regel p3"], page.FindAll(".vorschrift h2").Select(h => h.TextContent));
        Assert.Equal(["1", "2", "3"], page.FindAll(".vorschrift").Select(p => p.GetAttribute("data-k")));
        Assert.Equal(["absatz-p1", "absatz-p2", "absatz-p3"], stage.Side("a[data-h]").Select(a => a.GetAttribute("data-h")));
        Assert.Contains(stage.Context.JSInterop.Invocations, i => i.Identifier == "scrollToId" && "a-22222222".Equals(i.Arguments[0]));

        await page.FindAll("button").Single(b => b.TextContent == "Zur Kenntnis genommen").ClickAsync(new MouseEventArgs());
        await stage.Rules.Received(1).AcknowledgeAsync("p2", 3, Agent, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_search_names_the_section_and_the_words_around_a_hit()
    {
        await using var stage = new Stage();
        stage.Rules.GetDocumentAsync(default!, default).ReturnsForAnyArgs(Regulation());

        var page = stage.Regulation("/dienstverordnung?q=p3%20funk", Agent);

        var hit = Assert.Single(page.FindAll(".eintrag"));
        Assert.Equal("/dienstverordnung?abschnitt=a-22222222&absatz=p3&q=p3%20funk", hit.GetAttribute("href"));
        Assert.Contains("Wortlaut p3 zum Funk", hit.TextContent, StringComparison.Ordinal);
        Assert.Equal("Abschnitt 1: Im Dienst", page.Find("h2").TextContent);
    }

    [Fact]
    public async Task Those_who_only_read_get_no_button_that_writes()
    {
        await using var stage = new Stage(Policies.LeadershipPage);
        stage.Rules.GetDocumentAsync(default!, default).ReturnsForAnyArgs(Regulation(manage: true));

        var page = stage.Regulation("/dienstverordnung?abschnitt=a-22222222", Supervision);

        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Contains("Kenntnis", StringComparison.Ordinal)
            || b.TextContent.StartsWith("Nach ", StringComparison.Ordinal) || b.TextContent.StartsWith("Abschnitt", StringComparison.Ordinal));
        Assert.DoesNotContain(page.FindAll("a"), a => a.GetAttribute("href")!.EndsWith("neue-fassung", StringComparison.Ordinal));
        Assert.Contains(stage.Side("a"), a => a.TextContent == "Papierkorb");
    }

    [Fact]
    public async Task The_trash_is_neither_listed_nor_opened_for_an_agent()
    {
        await using var stage = new Stage(Policies.WriteAccess);
        stage.Rules.GetDocumentAsync(default!, default).ReturnsForAnyArgs(Regulation());

        var page = stage.Regulation("/dienstverordnung?tab=papierkorb", Agent);

        Assert.Equal("Wie arbeiten wir?", page.Find("h1").TextContent);
        Assert.DoesNotContain(stage.Side("a"), a => a.TextContent == "Papierkorb");
        await stage.Rules.DidNotReceive().GetTrashAsync(Arg.Any<CancellationToken>());
    }

    private static Document Guide(DocumentClassification level = DocumentClassification.None) => new()
    {
        Id = "d1", Title = "Leitfaden", Category = "Ausbildung", SecrecyLevel = level, CreatedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
        ContentHtml = "<h2 id=\"ablauf\">Ablauf</h2><p>Text</p>",
    };

    [Fact]
    public async Task A_document_opens_with_its_text_and_its_headings()
    {
        await using var stage = new Stage(Policies.WriteAccess);
        stage.Documents.GetAsync(default!, default, default, default, default).ReturnsForAnyArgs(Guide());

        var page = stage.Document("/dokumente/d1", Leader);

        Assert.Equal("Leitfaden", page.Find("h1").TextContent);
        Assert.NotNull(page.Find("[data-mitlesen]"));
        Assert.Equal("ablauf", Assert.Single(stage.Side("a[data-h]")).GetAttribute("data-h"));
        Assert.Equal("/dokumente/d1/bearbeiten", page.Find("a.knopf").GetAttribute("href"));
    }

    [Fact]
    public async Task A_partner_reads_the_document_and_nothing_about_our_records()
    {
        await using var stage = new Stage();
        stage.Documents.GetAsync(default!, default, default, default, default).ReturnsForAnyArgs(Guide());

        foreach (var tab in new[] { "", "?tab=akten", "?tab=einsicht", "?tab=kurzbrief" })
        {
            var page = stage.Document("/dokumente/d1" + tab, Partner);

            Assert.NotNull(page.Find("[data-mitlesen]"));
            Assert.Empty(page.FindAll("a.knopf"));
        }

        Assert.DoesNotContain(stage.Side("a"), a => a.TextContent is "Akten" or "Einsicht" or "FIBI-Kurzbrief");
        await stage.Documents.DidNotReceiveWithAnyArgs().GetAttachmentsAsync(default!, default!, default);
        await stage.Access.DidNotReceiveWithAnyArgs().CanManageAccessAsync(default!, default!, default);
        await stage.Tags.DidNotReceiveWithAnyArgs().GetForRecordAsync(default!, default!, default);
    }

    [Fact]
    public async Task Who_may_read_it_is_a_page_only_for_those_who_manage_it()
    {
        await using var stage = new Stage(Policies.WriteAccess);
        stage.Documents.GetAsync(default!, default, default, default, default).ReturnsForAnyArgs(Guide());

        var page = stage.Document("/dokumente/d1?tab=einsicht", Agent);

        Assert.NotNull(page.Find("[data-mitlesen]"));
        Assert.DoesNotContain(stage.Side("a"), a => a.TextContent == "Einsicht");
        await stage.Access.DidNotReceiveWithAnyArgs().GetAccessListAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_document_out_of_reach_says_only_that()
    {
        await using var stage = new Stage(Policies.WriteAccess);

        var page = stage.Document("/dokumente/d1", Agent);

        Assert.Equal("Dokument nicht gefunden oder nicht zugänglich.", page.Find("[role='alert']").TextContent);
        Assert.Equal(["/dokumente"], stage.Side("a").Select(a => a.GetAttribute("href")));
    }
}
