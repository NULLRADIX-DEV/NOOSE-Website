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

/// <summary>Taking a test on the real service: one question at a time, and nothing in the markup that helps to answer it.</summary>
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
        foreach (var word in new[] { Secret, "Keyword", "Correct", "Punkt", "richtig", "falsch", "von Hand", "Lösung", ">7<", "antwortbild", "punktzeichen", "testbogen" })
        {
            Assert.DoesNotContain(word, markup, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task No_state_of_a_running_test_holds_a_solution_or_a_value()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());

        for (var at = 0; at < 3; at++)
        {
            Assert.Equal($"Frage {at + 1} von 3", page.Find(".pruefung .stand").TextContent);
            HoldsNoKey(stage.Everything(page));
            await page.Find("[data-schritt=vor]").ClickAsync(new MouseEventArgs());
        }
        Assert.Equal("Fertig?", page.Find("h1").TextContent);
        HoldsNoKey(stage.Everything(page));
    }

    [Fact]
    public async Task Only_the_open_question_is_in_the_page()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());

        Assert.Contains("Was sagst du zuerst?", stage.Everything(page), StringComparison.Ordinal);
        Assert.DoesNotContain("Der Kanal ist gestört", stage.Everything(page), StringComparison.Ordinal);
        Assert.Equal(["1", "2"], page.FindAll("[data-wahl]").Select(i => i.GetAttribute("data-wahl")));
        Assert.Equal(40, page.FindAll(".wasser span").Count);
        Assert.Contains("Specht", page.Find(".wasser span").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_open_required_question_holds_the_hand_in_back_and_leads_there()
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());
        await page.FindAll("[data-wahl]")[0].ChangeAsync(new ChangeEventArgs { Value = "on" });
        for (var i = 0; i < 3; i++)
        {
            await page.Find("[data-schritt=vor]").ClickAsync(new MouseEventArgs());
        }

        await PressAsync(page, "Abgeben");

        Assert.Equal("Beantworte zuerst Frage 2 und 3.", page.Find("[role=alert]").TextContent);
        Assert.Null(stage.Stored(id).CompletedAt);

        await page.FindAll(".knapp .eintrag")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("Frage 3 von 3", page.Find(".pruefung .stand").TextContent);
    }

    [Fact]
    public async Task A_complete_test_is_handed_in_and_shows_no_result_yet()
    {
        await using var stage = new Stage();
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());

        await page.FindAll("[data-wahl]")[0].ChangeAsync(new ChangeEventArgs { Value = "on" });
        await page.Find("[data-schritt=vor]").ClickAsync(new MouseEventArgs());
        await page.FindAll("[data-wahl]")[0].ChangeAsync(new ChangeEventArgs { Value = "on" });
        await page.Find("[data-schritt=vor]").ClickAsync(new MouseEventArgs());
        await page.Find("#t-frei").InputAsync(new ChangeEventArgs { Value = "Ausweichkanal" });
        await page.Find("[data-schritt=vor]").ClickAsync(new MouseEventArgs());
        await PressAsync(page, "Abgeben");

        page.WaitForAssertion(() => Assert.Equal("Abgegeben", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        Assert.NotNull(stage.Stored(id).CompletedAt);
        Assert.Contains("Korrektur steht noch aus", page.Markup, StringComparison.Ordinal);
        HoldsNoKey(page.Markup);
    }

    [Fact]
    public async Task The_clock_starts_with_the_button_and_not_with_a_look()
    {
        await using var stage = new Stage(minutes: 30);
        var id = await stage.AssignAsync();
        var page = stage.Open(id, Taker());

        Assert.Equal("Bist du bereit?", page.Find("h1").TextContent);
        Assert.Null(stage.Stored(id).StartedAt);
        Assert.DoesNotContain("Was sagst du zuerst?", page.Markup, StringComparison.Ordinal);

        await PressAsync(page, "Test beginnen");

        page.WaitForAssertion(() => Assert.Equal("Frage 1 von 3", page.Find(".pruefung .stand").TextContent), TimeSpan.FromSeconds(10));
        Assert.NotNull(stage.Stored(id).DeadlineAt);
        Assert.Matches("Noch (29|30) Minuten", page.Find(".pruefuhr").TextContent);
    }

    [Fact]
    public async Task The_side_list_tells_answered_marked_and_open_apart()
    {
        await using var stage = new Stage();
        var page = stage.Open(await stage.AssignAsync(), Taker());
        await page.FindAll("[data-wahl]")[1].ChangeAsync(new ChangeEventArgs { Value = "on" });
        await page.Find("[data-merken]").ClickAsync(new MouseEventArgs());

        var knots = stage.Context.Render(stage.Shell.Side!).FindAll(".fragen button");
        Assert.True(stage.Shell.SideAlone);
        Assert.Equal(["Frage 1, beantwortet, gemerkt", "Frage 2, offen", "Frage 3, offen"], knots.Select(k => k.GetAttribute("aria-label")));
        Assert.Equal("step", knots[0].GetAttribute("aria-current"));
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
