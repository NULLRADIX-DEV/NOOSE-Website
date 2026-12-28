using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;
using NOOSE_Website.Components.Pages.Tests;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>Taking a test on the real service: all questions on one page, and nothing in the markup that helps to answer it.</summary>
public sealed class TestTakePageTests
{
    private const string Secret = "geheimwort";

    private static ClaimsPrincipal Taker(string id = "a1") => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent).WithCodename("Specht").Build();

    private static ClaimsPrincipal Hrb() => ClaimsPrincipalBuilder.Agent("hrb1").WithRank(Rank.SpecialAgent).AsHrb().WithCodename("Luchs").Build();

    private sealed class Stage : IAsyncDisposable
    {
        private readonly SqliteTestContext _db = new();

        public BunitContext Context { get; } = new();
        public AgentTestService Service { get; }
        public ShellPageState Shell { get; } = new();

        public Stage(int? minutes = null)
        {
            var broadcaster = new AgentTestBroadcaster();
            Service = new AgentTestService(_db.Factory, broadcaster, Substitute.For<INotificationService>(), new TrainingModuleService(_db.Factory),
                NullLogger<AgentTestService>.Instance);
            Fill(minutes);
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.JSInterop.SetupModule(ModuleImports.Pruefung).Mode = JSRuntimeMode.Loose;
            Context.Services.AddLogging();
            Context.Services.AddSingleton<IAgentTestService>(Service);
            Context.Services.AddSingleton(broadcaster);
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        }

        // a choice, a yes or no and a text a machine cannot grade
        private void Fill(int? minutes)
        {
            using var db = _db.NewContext();
            db.Users.AddRange(Seed.Agent("hrb1", Rank.SpecialAgent, configure: a => a.IsHRB = true), Seed.Agent("a1", Rank.SpecialAgent),
                Seed.Agent("a2", Rank.SpecialAgent));
            db.BewerbungTests.Add(new BewerbungTest { Id = "t", Title = "Funk im Einsatz", Usage = TestUsage.Intern, PassPercent = 50, TimeLimitMinutes = minutes });
            db.BewerbungTestQuestions.AddRange(
                new BewerbungTestQuestion { Id = "q1", TestId = "t", Type = TestQuestionType.MultipleChoice, Prompt = "Was sagst du zuerst?", Sorting = 1, Points = 7 },
                new BewerbungTestQuestion { Id = "q2", TestId = "t", Type = TestQuestionType.YesNo, Prompt = "Bestätigst du jeden Funkspruch?", Sorting = 2, Points = 7, CorrectYesNo = true },
                new BewerbungTestQuestion { Id = "q3", TestId = "t", Type = TestQuestionType.FreeText, Prompt = "Der Kanal ist gestört. Was tust du?", Sorting = 3, Points = 7, Keywords = Secret });
            db.BewerbungTestOptions.AddRange(
                new BewerbungTestOption { Id = "o1", QuestionId = "q1", Label = "Deinen Codenamen", IsCorrect = true, Sorting = 1 },
                new BewerbungTestOption { Id = "o2", QuestionId = "q1", Label = "Deinen Standort", Sorting = 2 });
            db.SaveChanges();
        }

        public async Task<string> AssignAsync(string agentId = "a1")
        {
            await Service.AssignAsync("t", new() { AgentIds = [agentId] }, null, Hrb());
            using var db = _db.NewContext();
            return db.AgentTestAssignments.Single(a => a.AgentId == agentId).Id;
        }

        public AgentTestAssignment Stored(string id)
        {
            using var db = _db.NewContext();
            return db.AgentTestAssignments.Single(a => a.Id == id);
        }

        public IRenderedComponent<TestTake> Open(string id, ClaimsPrincipal user)
        {
            var page = Context.Render<TestTake>(p => p.Add(t => t.AssignmentId, id)
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-busy]")), TimeSpan.FromSeconds(10));
            return page;
        }

        /// <summary>Everything the browser of the taker holds: the page and its side list.</summary>
        public string Everything(IRenderedComponent<TestTake> page) => page.Markup + (Shell.Side is { } side ? Context.Render(side).Markup : string.Empty);

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _db.Dispose();
        }
    }

    private static Task PressAsync(IRenderedComponent<TestTake> page, string label)
        => page.FindAll("button").First(b => b.TextContent.Trim() == label).ClickAsync(new MouseEventArgs());

    // the watermark carries the time of day
    private static void HoldsNoKey(string markup)
    {
        // two drawings are named after their dots
        markup = markup.Replace("punktbalken", string.Empty, StringComparison.Ordinal).Replace("punktzeichen", string.Empty, StringComparison.Ordinal);
        foreach (var word in new[] { Secret, "Keyword", "Correct", "Punkt", "richtig", "falsch", "von Hand", "Lösung", ">7<", "antwortbild", "Kategorie" })
        {
            Assert.DoesNotContain(word, markup, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static AngleSharp.Dom.IElement Closing(IRenderedComponent<TestTake> page) => page.Find(".testschluss .standwort");

    [Fact]
    public async Task All_questions_stand_on_one_page_and_none_holds_a_solution_or_a_value()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());

        Assert.Equal("Funk im Einsatz", page.Find("h1").TextContent);
        Assert.Equal(["Was sagst du zuerst?", "Bestätigst du jeden Funkspruch?", "Der Kanal ist gestört. Was tust du?"],
            page.FindAll(".fragenliste > .testfeld h2").Select(h => h.TextContent));
        Assert.Equal(["Pflicht", "Pflicht", "Pflicht"], page.FindAll(".fragekopf .rechts").Select(r => r.TextContent));
        HoldsNoKey(stage.Everything(page));

        await AnswerAllAsync(page);
        HoldsNoKey(stage.Everything(page));
    }

    [Fact]
    public async Task The_mark_of_the_taker_lies_over_the_questions()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());

        Assert.Equal(40, page.FindAll(".pruefung .wasser span").Count);
        Assert.Contains("Specht", page.Find(".wasser span").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_bar_and_the_numbers_follow_the_answers()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());
        Assert.Equal("0 von 3 beantwortet", page.Find(".pruefleiste .zahl").TextContent);

        await page.FindAll(".antworten input")[1].ChangeAsync(new ChangeEventArgs { Value = "on" });

        Assert.Equal("1 von 3 beantwortet", page.Find(".pruefleiste .zahl").TextContent);
        Assert.Equal(["Frage 1, beantwortet", "Frage 2, Pflicht, offen", "Frage 3, Pflicht, offen"],
            page.FindAll(".fragennavi button").Select(b => b.GetAttribute("aria-label")));
        // each number leads to a question that is there
        Assert.All(page.FindAll("[data-zu]"), b => Assert.Single(page.FindAll($"#{b.GetAttribute("data-zu")}")));
        Assert.Equal("Zwei Pflichtfragen sind noch offen.", Closing(page).TextContent.Trim());
        Assert.Equal("Zu Frage 2", page.Find(".testschluss [data-zu]").TextContent);
    }

    [Fact]
    public async Task An_open_required_question_holds_the_hand_in_back()
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());
        await page.FindAll(".antworten input")[0].ChangeAsync(new ChangeEventArgs { Value = "on" });

        await PressAsync(page, "Test abgeben");

        Assert.Equal("Beantworte zuerst Frage 2 und 3.", page.Find("[role=alert]").TextContent);
        Assert.Null(stage.Stored(id).CompletedAt);
    }

    private static async Task AnswerAllAsync(IRenderedComponent<TestTake> page)
    {
        await page.FindAll(".antworten input")[0].ChangeAsync(new ChangeEventArgs { Value = "on" });
        // the first answer of the second question
        await page.FindAll(".antworten input")[2].ChangeAsync(new ChangeEventArgs { Value = "on" });
        await page.Find(".pruefung textarea").InputAsync(new ChangeEventArgs { Value = "Ausweichkanal" });
    }

    [Fact]
    public async Task A_complete_test_is_handed_in_and_shows_no_result_yet()
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());

        await AnswerAllAsync(page);
        Assert.Equal("Alle Fragen sind beantwortet.", Closing(page).TextContent.Trim());
        await PressAsync(page, "Test abgeben");

        page.WaitForAssertion(() => Assert.Equal("Abgegeben", page.Find(".testfeld h2").TextContent), TimeSpan.FromSeconds(10));
        Assert.NotNull(stage.Stored(id).CompletedAt);
        Assert.Contains("Korrektur steht noch aus", page.Markup, StringComparison.Ordinal);
        HoldsNoKey(page.Markup);
    }

    /// <summary>The own result says how much, never which question.</summary>
    [Fact]
    public async Task A_graded_test_shows_verdict_percent_and_limit_but_no_question()
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        await AnswerAllAsync(stage.Open(id, Taker()));
        await stage.Service.SubmitAsync(id, stage.Stored(id).AttemptCount, [new() { QuestionId = "q1", SelectedOptionIds = ["o1"] },
            new() { QuestionId = "q2", FreeText = "Nein" }, new() { QuestionId = "q3", FreeText = "Ausweichkanal" }], Taker());
        await stage.Service.SetAwardedPointsAsync(id, "q3", 7, Hrb());
        await stage.Service.CompleteGradingAsync(id, Hrb());

        var page = stage.Open(id, Taker());

        Assert.Equal("Bestanden", page.Find(".kopf-zeile .standwort").TextContent.Trim());
        Assert.Equal("67\u00a0%", page.Find(".grosszahl").TextContent);
        Assert.Contains("14 von 21 Punkten", page.Markup, StringComparison.Ordinal);
        Assert.Equal("67 Prozent, Grenze 50 Prozent", page.Find(".punktbalken").GetAttribute("aria-label"));
        foreach (var word in new[] { Secret, "Was sagst du zuerst?", "Der Kanal ist gestört", "antwortbild", "Lösung" })
        {
            Assert.DoesNotContain(word, page.Markup, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_clock_starts_with_the_button_and_not_with_a_look()
    {
        await using var stage = new Stage(minutes: 30);
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());

        Assert.Equal("Bereit zum Start", page.Find(".testfeld h2").TextContent);
        Assert.Null(stage.Stored(id).StartedAt);
        Assert.DoesNotContain("Was sagst du zuerst?", page.Markup, StringComparison.Ordinal);

        await PressAsync(page, "Test jetzt starten");

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".fragenliste > .testfeld").Count), TimeSpan.FromSeconds(10));
        Assert.NotNull(stage.Stored(id).DeadlineAt);
        Assert.Matches("Noch (29|30) Minuten", page.Find(".pruefleiste .uhr").TextContent);
    }

    /// <summary>The test of somebody else, a reader and a partner get the same page as an address that does not exist.</summary>
    [Theory]
    [InlineData("other")]
    [InlineData("administration")]
    [InlineData("supervision")]
    [InlineData("partner")]
    [InlineData("demo")]
    public async Task A_foreign_attempt_opens_for_nobody_else(string who)
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        var user = who switch
        {
            "other" => Taker("a2"),
            "administration" => Hrb(),
            "supervision" => ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.Director).AsTeamLead().Build(),
            "partner" => ClaimsPrincipalBuilder.Agent("a1").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build(),
            _ => ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.Director).AsDemo().Build(),
        };

        var page = stage.Open(id, user);

        Assert.Equal("Diesen Test gibt es nicht", page.Find("h1").TextContent);
        Assert.DoesNotContain("Funk im Einsatz", page.Markup, StringComparison.Ordinal);
        Assert.Null(stage.Stored(id).StartedAt);
    }
}
