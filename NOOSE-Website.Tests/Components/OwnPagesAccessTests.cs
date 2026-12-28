using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using NOOSE_Website.Components.Own.Nr;
using NOOSE_Website.Components.Pages.Administration;
using NOOSE_Website.Components.Pages.Partner;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Feedback;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Administration;
using NOOSE_Website.Services.Handbook;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>Who reads what of a proceeding, an inquiry of parliament, a report and the requests of a partner.</summary>
public sealed class OwnPagesAccessTests
{
    private static readonly DateTime Now = DateTime.UtcNow;
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static readonly ClaimsPrincipal Accused = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Handler = ClaimsPrincipalBuilder.Agent("h").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Supervision = ClaimsPrincipalBuilder.Agent("s").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("p").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IDisciplinaryService Disciplinary { get; } = Substitute.For<IDisciplinaryService>();
        public IParliamentService Parliament { get; } = Substitute.For<IParliamentService>();
        public IFeedbackService Feedback { get; } = Substitute.For<IFeedbackService>();
        public IPartnerShareService Shares { get; } = Substitute.For<IPartnerShareService>();
        public ShellPageState Shell { get; } = new();

        public Stage()
        {
            var preferences = Substitute.For<INavPreferencesService>();
            preferences.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new NavPreferences());
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.Services.AddLogging();
            Context.Services.AddMudServices();
            Context.Services.AddSingleton(Disciplinary);
            Context.Services.AddSingleton(Parliament);
            Context.Services.AddSingleton(Feedback);
            Context.Services.AddSingleton(Shares);
            Context.Services.AddSingleton(preferences);
            Context.Services.AddSingleton(new GlossaryAnnotateCache());
            Context.Services.AddSingleton(Substitute.For<IHandbookService>());
            Context.Services.AddSingleton(Substitute.For<IMentionService>());
            Context.Services.AddSingleton(Substitute.For<ITextImageService>());
            Context.Services.AddSingleton(Substitute.For<ITextSnippetService>());
            Context.Services.AddSingleton(Substitute.For<IPlaceholderService>());
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        }

        public IRenderedComponent<TPage> Open<TPage>(ClaimsPrincipal user, string address, params (string Name, object Value)[] parameters) where TPage : IComponent
        {
            Context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
            return Context.Render<TPage>(p =>
            {
                foreach (var (name, value) in parameters)
                {
                    p.TryAdd(name, value);
                }
                p.AddCascadingValue(Task.FromResult(new AuthenticationState(user)));
                p.AddCascadingValue(Shell);
            });
        }

        public List<string> SideLinks()
            => Shell.Side is { } side ? Context.Render(side).FindAll("a").Select(a => a.GetAttribute("href")!).ToList() : [];

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    // ---------- proceeding ----------

    private static DisciplinaryView Proceeding(DisciplinaryStatus status, bool mayHandle) => new(new DisciplinaryProceeding
    {
        Id = "d1", CaseNumber = "DV-1", AgentId = "me", Status = status, Grounds = "<p>der Vorwurf</p>", Facts = "<p>der Hergang</p>", Reasoning = "<p>darum</p>",
        OpenedAt = Now.AddDays(-9), ClosedAt = DisciplinaryRules.IsClosed(status) ? Now : null, Measure = DisciplinaryMeasure.Reprimand,
    }, "Marder", "Marder", Rank.SpecialAgent, mayHandle);

    [Fact]
    public async Task The_accused_reads_the_outcome_without_grounds_notes_or_actions()
    {
        await using var stage = new Stage();
        stage.Disciplinary.GetAsync("d1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Proceeding(DisciplinaryStatus.Decided, false));

        // an address with another part opens nothing either
        var page = stage.Open<DisciplinaryDetail>(Accused, "/administration/disziplinar/d1?tab=kommentare", ("Id", "d1"));

        page.WaitForAssertion(() => Assert.Equal("Marder", page.Find("h1").TextContent), Wait);
        Assert.DoesNotContain("der Vorwurf", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Anlass", page.Markup, StringComparison.Ordinal);
        Assert.Contains("der Hergang", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("details.menu"));
        Assert.Equal(["Drucken", "Zur Personalakte"], page.FindAll(".taten a").Select(a => a.TextContent.Trim()));
        Assert.Empty(page.FindAll(".taten button"));
        Assert.DoesNotContain(stage.SideLinks(), l => l.Contains("tab=", StringComparison.Ordinal) || l.StartsWith("/administration/ermittlungsverfahren", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Who_handles_a_running_one_closes_it_and_who_only_reads_does_not()
    {
        await using var stage = new Stage();
        stage.Disciplinary.GetAsync("d1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(c => Proceeding(DisciplinaryStatus.Open, c.Arg<ClaimsPrincipal>() == Handler));

        var handler = stage.Open<DisciplinaryDetail>(Handler, "/administration/disziplinar/d1", ("Id", "d1"));
        handler.WaitForAssertion(() => Assert.Contains("Abschließen", handler.Markup, StringComparison.Ordinal), Wait);
        Assert.Contains("der Vorwurf", handler.Markup, StringComparison.Ordinal);
        Assert.Contains(stage.SideLinks(), l => l.EndsWith("tab=kommentare", StringComparison.Ordinal));

        var reader = stage.Open<DisciplinaryDetail>(Supervision, "/administration/disziplinar/d1", ("Id", "d1"));
        reader.WaitForAssertion(() => Assert.Contains("der Vorwurf", reader.Markup, StringComparison.Ordinal), Wait);
        Assert.Empty(reader.FindAll(".taten button, details.menu"));
    }

    [Fact]
    public async Task A_proceeding_one_may_not_read_says_nothing_about_itself()
    {
        await using var stage = new Stage();
        stage.Disciplinary.GetAsync("d1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns((DisciplinaryView?)null);

        var page = stage.Open<DisciplinaryDetail>(Accused, "/administration/disziplinar/d1", ("Id", "d1"));

        page.WaitForAssertion(() => Assert.Single(page.FindAll("[role=alert]")), Wait);
        Assert.Empty(page.FindAll("h1"));
        Assert.Empty(stage.SideLinks());
    }

    // ---------- parliament ----------

    [Fact]
    public async Task Parliament_reads_its_inquiry_without_a_name_of_the_house()
    {
        await using var stage = new Stage();
        stage.Parliament.GetAsync("p1", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new ParliamentView(new ParliamentaryInquiry
        {
            Id = "p1", CaseNumber = "PA-1", Title = "Hafen", Question = "Wie viele?", SubmitterName = "Weber", FromParliament = true, Status = ParliamentaryInquiryStatus.InProgress,
            ReceivedAt = Now.AddDays(-2), DueAt = Now.AddDays(5), AssignedToId = "h",
        }, "Falke", false));

        var page = stage.Open<ParliamentDetail>(Partner, "/parlament/p1?tab=kommentare", ("Id", "p1"));

        page.WaitForAssertion(() => Assert.Equal("Hafen", page.Find("h1").TextContent), Wait);
        Assert.DoesNotContain("Falke", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".taten, details.menu"));
        Assert.Equal(["/parlament/p1", "/parlament"], stage.SideLinks());
    }

    // ---------- feedback ----------

    private static FeedbackRow Report(string agentId) => new("r1", FeedbackKind.Bug, FeedbackStatus.New, "/personen", null, "Die Liste springt", agentId, "Luchs", Now, null, null, null);

    [Theory]
    [InlineData("me", true)]
    [InlineData("other", false)]
    public async Task An_agent_reads_every_report_and_deletes_only_the_own(string author, bool deletes)
    {
        await using var stage = new Stage();
        stage.Feedback.GetInboxAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<FeedbackRow> { Report(author) });

        var page = stage.Open<ReportCase>(Accused, "/feedback?tab=eingang&meldung=r1", ("Id", "r1"), ("Tab", "eingang"), ("User", Accused));

        page.WaitForAssertion(() => Assert.Contains("Die Liste springt", page.Markup, StringComparison.Ordinal), Wait);
        Assert.DoesNotContain("Speichern", page.Markup, StringComparison.Ordinal);
        Assert.Equal(deletes ? 1 : 0, page.FindAll("details.menu").Count);
    }

    [Fact]
    public async Task The_supervision_reads_a_report_and_decides_nothing()
    {
        await using var stage = new Stage();
        stage.Feedback.GetInboxAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<FeedbackRow> { Report("other") });

        var page = stage.Open<ReportCase>(Supervision, "/feedback?tab=eingang&meldung=r1", ("Id", "r1"), ("Tab", "eingang"), ("User", Supervision));

        page.WaitForAssertion(() => Assert.Contains("Die Liste springt", page.Markup, StringComparison.Ordinal), Wait);
        Assert.Empty(page.FindAll(".taten button, details.menu, input[type=radio]"));
    }

    // ---------- partner ----------

    [Fact]
    public async Task A_partner_asks_in_its_own_words_and_an_agent_only_reads_where_it_happens()
    {
        await using var stage = new Stage();
        stage.Shares.GetMyPartnerInquiriesAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new List<Request> { new() { TargetDesignation = "Mara Lindholm", Status = RequestStatus.Requested, CreatedAt = Now } });

        var partner = stage.Open<PartnerInquiries>(Partner, "/anfragen");
        partner.WaitForAssertion(() => Assert.Equal("Was möchten Sie sehen?", partner.Find("h1").TextContent), Wait);
        Assert.Contains("Mara Lindholm", partner.Markup, StringComparison.Ordinal);
        Assert.Single(partner.FindAll("form"));

        var agent = stage.Open<PartnerInquiries>(Accused, "/anfragen");
        agent.WaitForAssertion(() => Assert.Equal("Wer darf was sehen?", agent.Find("h1").TextContent), Wait);
        Assert.Empty(agent.FindAll("form"));
        await stage.Shares.Received(1).GetMyPartnerInquiriesAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }
}
