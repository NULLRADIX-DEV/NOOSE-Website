using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Duty.Nr;
using NOOSE_Website.Components.Pages.Followups;
using NOOSE_Website.Components.Pages.Tests;
using NOOSE_Website.Components.Pages.Watchlist;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Notifications;
using NOOSE_Website.Models.Radio;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Prefetch;
using NSubstitute;
using RadioPlanPage = NOOSE_Website.Components.Pages.Radio.RadioPlan;
using TestsPage = NOOSE_Website.Components.Pages.Tests.Tests;

namespace NOOSE_Website.Tests.Components;

/// <summary>Who gets which page and which action on the tests, the radio plan, the follow-ups and the followed records.</summary>
public sealed class DutyPageAccessTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Hrb = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).AsHrb().Build();
    private static readonly ClaimsPrincipal Supervision = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IAgentTestService Tests { get; } = Substitute.For<IAgentTestService>();
        public IBewerbungTestService Catalog { get; } = Substitute.For<IBewerbungTestService>();
        public IRadioService Radio { get; } = Substitute.For<IRadioService>();
        public ITaskforceService Taskforces { get; } = Substitute.For<ITaskforceService>();
        public IFollowupService Followups { get; } = Substitute.For<IFollowupService>();
        public IWatchlistService Watchlist { get; } = Substitute.For<IWatchlistService>();
        public IThreatTrendService Trends { get; } = Substitute.For<IThreatTrendService>();
        public INotificationService Notifications { get; } = Substitute.For<INotificationService>();
        public ShellPageState Shell { get; } = new();

        public Stage()
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Tests);
            Context.Services.AddSingleton(Catalog);
            Context.Services.AddSingleton(Radio);
            Context.Services.AddSingleton(Taskforces);
            Context.Services.AddSingleton(Followups);
            Context.Services.AddSingleton(Watchlist);
            Context.Services.AddSingleton(Trends);
            Context.Services.AddSingleton(Notifications);
            Context.Services.AddSingleton(new AgentTestBroadcaster());
            Context.Services.AddSingleton(Substitute.For<IMentionService>());
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.Services.AddSingleton(new PrefetchCache(new PartnerReleaseGeneration(), TimeProvider.System));
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Tests.GetMineAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow>());
            Tests.GetOverviewAsync(Arg.Any<AgentTestFilter>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow>());
            Catalog.GetCatalogAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<TestCatalogRow>());
            Radio.GetPlanAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new RadioPlan([], []));
            Taskforces.GetListAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<ArchiveFilter>(), Arg.Any<CancellationToken>()).Returns(new List<Taskforce>());
            Notifications.GetInboxAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<NotificationInboxQuery>(), Arg.Any<CancellationToken>()).Returns(NotificationInboxPage.Empty);
            Trends.GetSparklinesAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, IReadOnlyList<int>>());
        }

        public IRenderedComponent<TPage> Open<TPage>(ClaimsPrincipal user, string address, params (string Name, object Value)[] parameters)
            where TPage : IComponent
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
            => Shell.Side is { } side ? Context.Render(side).FindAll(".seiten a").Select(a => a.GetAttribute("href")!).ToList() : [];

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static void Rows<TPage>(IRenderedComponent<TPage> page, int count) where TPage : IComponent
        => page.WaitForAssertion(() => Assert.Equal(count, page.FindAll(".zeile[data-id]").Count), TimeSpan.FromSeconds(10));

    private static void TableRows<TPage>(IRenderedComponent<TPage> page, int count) where TPage : IComponent
        => page.WaitForAssertion(() => Assert.Equal(count, page.FindAll(".testtafel tbody tr:not([aria-hidden])").Count), TimeSpan.FromSeconds(10));

    private static List<string> Labels<TPage>(IRenderedComponent<TPage> page, string selector) where TPage : IComponent
        => page.FindAll(selector).Select(e => e.TextContent.Trim()).ToList();

    private static AgentTestRow Waiting(string id, string agentId = "a1")
        => new(id, agentId, "Specht", "t", "Funk im Einsatz", Now.AddDays(-3), "Luchs", null, Now.AddDays(-1), null, Now.AddHours(-3), false, null, null, null, null, null);

    // ---------- tests ----------

    [Fact]
    public async Task An_ordinary_agent_only_gets_the_own_tests_whatever_the_address_says()
    {
        await using var stage = new Stage();

        var page = stage.Open<TestsPage>(Agent, "/tests?tab=korrektur");

        page.WaitForAssertion(() => Assert.Equal("Was steht an?", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        Assert.Empty(stage.SideLinks());
        await stage.Tests.DidNotReceiveWithAnyArgs().GetOverviewAsync(default, default!, default);
    }

    [Fact]
    public async Task The_supervision_reads_the_desk_but_gets_no_action()
    {
        await using var stage = new Stage();
        stage.Tests.GetOverviewAsync(AgentTestFilter.ZuKorrigieren, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { Waiting("x") });

        var page = stage.Open<TestDeskPage>(Supervision, "/tests?tab=korrektur", ("Pages", TestPages.Pages(TestPages.Grading, Supervision)), ("User", Supervision));

        TableRows(page, 1);
        // an account that takes no tests is not led to a page without any
        Assert.Equal(["/tests?tab=korrektur", "/tests?tab=katalog"], stage.SideLinks());
        Assert.Empty(page.FindAll(".knopf, .testtafel tbody button"));
        Assert.Equal("Ansehen", page.Find(".handgriff a").TextContent);
    }

    [Fact]
    public async Task Who_takes_no_tests_lands_on_what_waits_for_points()
    {
        await using var stage = new Stage();

        var page = stage.Open<TestsPage>(Supervision, "/tests");

        page.WaitForAssertion(() => Assert.Equal("Was wartet auf Punkte?", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        await stage.Tests.DidNotReceiveWithAnyArgs().GetMineAsync(default!, default);
        Assert.Equal(TestPages.Mine, TestPages.Known(null, Agent));
        Assert.Equal(TestPages.Mine, TestPages.Known(null, Hrb));
        Assert.Equal(TestPages.Mine, TestPages.Known(TestPages.Grading, Partner));
        Assert.Equal(TestPages.Mine, TestPages.Known(TestPages.Grading, Agent));
    }

    [Fact]
    public async Task Who_corrects_gets_the_three_parts_with_the_number_that_waits()
    {
        await using var stage = new Stage();
        stage.Tests.GetOverviewAsync(AgentTestFilter.ZuKorrigieren, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new List<AgentTestRow> { Waiting("x"), Waiting("own", "me") });

        var page = stage.Open<TestsPage>(Hrb, "/tests");

        page.WaitForAssertion(() => Assert.Equal("Was steht an?", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        var side = stage.Context.Render(stage.Shell.Side!);
        Assert.Equal(["Meine Tests", "Zuweisungen & Korrektur", "Katalog"], side.FindAll(".seiten a > span").Select(s => s.TextContent));
        Assert.Equal("Administration Division und Führung", side.Find("h2").TextContent);
        Assert.Equal("2", side.Find(".seiten a > b").TextContent);
    }

    [Fact]
    public async Task The_administration_assigns_and_withdraws_but_not_the_own_attempt()
    {
        await using var stage = new Stage();
        stage.Tests.GetOverviewAsync(AgentTestFilter.ZuKorrigieren, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { Waiting("x"), Waiting("own", "me") });

        var page = stage.Open<TestDeskPage>(Hrb, "/tests?tab=korrektur", ("Pages", TestPages.Pages(TestPages.Grading, Hrb)), ("User", Hrb));

        TableRows(page, 2);
        Assert.Equal("Zurückziehen", Assert.Single(Labels(page, ".testtafel tbody button")));
        Assert.Equal(["Korrigieren", "Ansehen"], Labels(page, ".handgriff a"));
        Assert.Contains("Test zuweisen", Labels(page, ".knopf"));
    }

    [Fact]
    public async Task The_table_has_the_columns_and_filters_it_always_had_and_the_name_leads_to_the_agent()
    {
        await using var stage = new Stage();
        var graded = Waiting("g") with { GradedAt = Now, Points = 43, MaxPoints = 50, Passed = true };
        stage.Tests.GetOverviewAsync(AgentTestFilter.Erledigt, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { graded });

        var page = stage.Open<TestDeskPage>(Hrb, "/tests?tab=korrektur&stand=korrigiert", ("Pages", TestPages.Pages(TestPages.Grading, Hrb)), ("User", Hrb));

        TableRows(page, 1);
        Assert.Equal(["Agent", "Test", "Fällig", "Stand", "Ergebnis", "Aktion"], Labels(page, ".testtafel th"));
        Assert.Equal(["Offen (0)", "Zu korrigieren (0)", "Überfällig (0)", "Korrigiert", "Alle"], Labels(page, ".testwahl .arten label"));
        Assert.Equal("43 von 50, 86\u00a0%", page.Find("td[data-name=Ergebnis] .t").TextContent);
        Assert.Equal("/tests/korrektur/g", page.Find(".handgriff a").GetAttribute("href"));
        Assert.Contains("a1", page.Find("td[data-name=Agent] a").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_catalogue_offers_its_actions_only_to_who_writes()
    {
        foreach (var (user, buttons) in new[] { (Hrb, 2), (Supervision, 0) })
        {
            await using var stage = new Stage();
            stage.Catalog.GetCatalogAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<TestCatalogRow>
            {
                new(new BewerbungTest { Id = "t", Title = "Funk im Einsatz", Usage = TestUsage.Intern, IsActive = true }, 5, 9, null),
            });

            var page = stage.Open<TestCatalogPage>(user, "/tests?tab=katalog", ("Pages", TestPages.Pages(TestPages.Catalog, user)), ("User", user));

            TableRows(page, 1);
            Assert.Equal("/bewerbungs-tests/t", page.Find("td[data-name=Titel] a").GetAttribute("href"));
            Assert.Equal(buttons, page.FindAll(".testtafel tbody button").Count);
            Assert.Equal(buttons / 2, page.FindAll("#neuer-test").Count);
        }
    }

    [Fact]
    public async Task Who_only_reads_is_not_asked_for_own_tests()
    {
        await using var stage = new Stage();

        var page = stage.Open<OwnTestsPage>(Supervision, "/tests", ("Pages", TestPages.Pages(TestPages.Mine, Supervision)), ("User", Supervision));

        page.WaitForAssertion(() => Assert.Contains("liest nur mit", page.Find(".kern").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        await stage.Tests.DidNotReceiveWithAnyArgs().GetMineAsync(default!, default);
    }

    [Fact]
    public async Task Every_own_test_has_a_field_with_its_state_and_one_action()
    {
        await using var stage = new Stage();
        var open = new AgentTestRow("o", "me", "Ich", "t", "Funk im Einsatz", Now.AddDays(-3), "Luchs", Now.AddDays(3), null, null, null, false, 20, null, null, null, null);
        var late = open with { AssignmentId = "l", TestTitle = "Verfolgungsfahrten", DueAt = Now.AddDays(-1) };
        var runs = open with { AssignmentId = "r", TestTitle = "Spuren", StartedAt = Now.AddMinutes(-5), DeadlineAt = Now.AddMinutes(15) };
        var done = open with { AssignmentId = "d", TestTitle = "Umgang mit Quellen", StartedAt = Now.AddDays(-9), CompletedAt = Now.AddDays(-9), GradedAt = Now.AddDays(-8), Points = 6, MaxPoints = 7, Passed = true };
        stage.Tests.GetMineAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { open, late, runs, done });

        var page = stage.Open<OwnTestsPage>(Agent, "/tests", ("Pages", TestPages.Pages(TestPages.Mine, Agent)), ("User", Agent));

        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll(".testkarte").Count), TimeSpan.FromSeconds(10));
        Assert.Equal(["Zu erledigen", "Abgegeben"], Labels(page, ".testteil > span"));
        Assert.Equal(["3", "1"], Labels(page, ".testteil > b"));
        Assert.Equal(["Spuren", "Verfolgungsfahrten", "Funk im Einsatz", "Umgang mit Quellen"], Labels(page, ".testkarte h3"));
        Assert.Equal(["Läuft", "Überfällig", "Offen", "Korrigiert"], Labels(page, ".testkarte header .standwort"));
        Assert.Equal(["Fortsetzen", "Starten", "Starten", "Ansehen"], Labels(page, ".testkarte footer a"));
        Assert.Equal("/tests/r", page.Find(".testkarte footer a").GetAttribute("href"));
        Assert.StartsWith("Noch 1", page.Find(".testkarte .punktbalken + small").TextContent, StringComparison.Ordinal);
        Assert.Equal("86\u00a0%", page.Find(".prozent > b").TextContent);
        Assert.Equal("Bestanden", page.Find(".prozent .standwort").TextContent.Trim());
        await stage.Tests.Received(1).GetMineAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    // ---------- correcting ----------

    private static TestEvaluation Handed()
        => new("Funk im Einsatz", Now, 0, 6, 60, null, null,
        [
            new(null, "q1", TestQuestionType.YesNo, "Bestätigst du jeden Funkspruch?", "Nein", false, null, null, false, 2, 0, "Ja", [], []),
            new(null, "q2", TestQuestionType.FreeText, "Der Kanal ist gestört. Was tust du?", "Ausweichkanal", null, null, null, null, 4, 0, null, ["Ausweichkanal"], ["Codename"]),
        ]);

    private static Stage Correction(string agentId = "a1")
    {
        var stage = new Stage();
        stage.Tests.GetAssignmentAsync("x", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new AgentTestAssignment { Id = "x", AgentId = agentId, TestId = "t", StartedAt = Now.AddHours(-2), CompletedAt = Now.AddHours(-1) });
        stage.Tests.GetRowAsync("x", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Waiting("x", agentId));
        stage.Tests.GetEvaluationAsync("x", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Handed());
        return stage;
    }

    private static void Graded(IRenderedComponent<TestGrade> page, int count = 2)
        => page.WaitForAssertion(() => Assert.Equal(count, page.FindAll(".fragenliste .frage").Count), TimeSpan.FromSeconds(10));

    [Fact]
    public async Task All_answers_stand_open_below_each_other_in_the_order_of_the_test()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        Graded(page);

        Assert.Equal("Funk im Einsatz", page.Find("h1").TextContent);
        Assert.Equal("Zugewiesen an Specht", page.Find(".kern").TextContent);
        Assert.Equal("0 von 6 Punkten", page.Find(".erreicht > span").TextContent);
        Assert.Equal(["Bestätigst du jeden Funkspruch?", "Der Kanal ist gestört. Was tust du?"], Labels(page, ".frage h2"));
        Assert.Equal(["Falsch", "Offen"], Labels(page, ".frage .bogenkopf .standwort"));
        Assert.Equal(["Alle (2)", "Offen (1)", "Falsch (1)"], Labels(page, ".testfilter label"));
        Assert.Equal("Ausweichkanal", Assert.Single(Labels(page, ".schlagworte .da")));
        Assert.Equal("Codename fehlt", Assert.Single(Labels(page, ".schlagworte li:not(.da)")));
        Assert.Contains("Eine Antwort braucht noch deine Punkte.", page.Find(".testschluss").TextContent, StringComparison.Ordinal);
        Assert.True(page.Find(".testschluss .knopf").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Wrong_and_right_stand_around_the_points_between()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        Graded(page);

        Assert.Equal(["Falsch", "1", "Richtig", "Falsch", "1", "2", "3", "Richtig"], Labels(page, ".noten button"));
        Assert.Equal("true", page.Find(".noten button").GetAttribute("aria-pressed"));

        await page.FindAll(".noten button").Single(b => b.TextContent == "3").ClickAsync(new MouseEventArgs());
        await stage.Tests.Received(1).SetAwardedPointsAsync("x", "q2", 3, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        await page.FindAll(".noten button")[^1].ClickAsync(new MouseEventArgs());
        await stage.Tests.Received(1).SetAwardedPointsAsync("x", "q2", 4, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_right_answer_the_tick_and_the_slip_each_have_a_mark_and_a_word()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        Graded(page);

        var right = Assert.Single(page.FindAll(".antwortbild .gilt"));
        Assert.Equal("Ja", right.QuerySelector(".a")!.TextContent);
        Assert.Equal("Richtig", right.QuerySelector("b")!.TextContent.Trim());
        Assert.NotNull(right.QuerySelector("svg circle"));
        Assert.DoesNotContain("gesetzt", right.ClassName, StringComparison.Ordinal);
        var slip = Assert.Single(page.FindAll(".antwortbild .daneben.gesetzt"));
        Assert.Equal("Nein", slip.QuerySelector(".a")!.TextContent);
        Assert.Contains("Angekreuzt", slip.TextContent, StringComparison.Ordinal);
        Assert.Equal("Falsch", slip.QuerySelector("b")!.TextContent.Trim());
    }

    [Fact]
    public async Task The_open_ones_are_shown_alone_and_a_closed_correction_folds_its_answers()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        Graded(page);
        await page.FindAll(".testschluss button").Single(b => b.TextContent == "Offene zeigen").ClickAsync(new MouseEventArgs());
        Assert.Equal("Offen", Assert.Single(Labels(page, ".frage .bogenkopf .standwort")));

        await using var closed = Correction();
        closed.Tests.GetEvaluationAsync("x", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Handed() with { GradedAt = Now, GradedByName = "Luchs" });
        var done = closed.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        done.WaitForAssertion(() => Assert.Contains("von Luchs", done.Markup, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Empty(done.FindAll(".frage, .testschluss"));
        await done.FindAll("button").Single(b => b.TextContent == "Antworten ansehen").ClickAsync(new MouseEventArgs());
        Graded(done);
        Assert.Empty(done.FindAll(".noten"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Who_only_reads_and_whose_own_test_it_is_gives_no_points(bool supervision)
    {
        await using var stage = Correction(supervision ? "a1" : "me");
        var page = stage.Open<TestGrade>(supervision ? Supervision : Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        Graded(page);

        Assert.Empty(page.FindAll(".menu, .noten, .testschluss"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Contains("freigeben", StringComparison.Ordinal));
    }

    // ---------- radio ----------

    private static RadioPlan Plan(bool classified = false)
        => new([new("c", "411.7", "Leitstelle", RadioScope.Noose, null, null, null, null, classified)], [new("f", "Vagos", "12.4", DocumentClassification.None, true)]);

    [Fact]
    public async Task Only_who_writes_edits_a_channel_and_nobody_a_faction_line()
    {
        foreach (var (user, menus) in new[] { (Agent, 1), (Supervision, 0), (Partner, 0) })
        {
            await using var stage = new Stage();
            stage.Radio.GetPlanAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Plan());

            var page = stage.Open<RadioPlanPage>(user, "/funk");

            Rows(page, 2);
            Assert.Equal(menus, page.FindAll(".zeilen .menu").Count);
            Assert.Equal(menus, page.FindAll(".knopf").Count(b => b.TextContent.Contains("Neuer Kanal", StringComparison.Ordinal)));
            // the picker's taskforces are read for writers only
            await stage.Taskforces.Received(menus).GetListAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<ArchiveFilter>(), Arg.Any<CancellationToken>());
        }
    }

    // ---------- follow-ups ----------

    [Fact]
    public async Task The_backlog_is_linked_for_the_leadership_and_actions_are_for_writers()
    {
        var plan = new FollowupPlan([new("w", "Milo Varga (FIB-P-1)", "/personen/m", "Person", Now, "Nachfragen.", FollowupBucket.Today, nameof(Person), "m")], 0, false);
        foreach (var (user, links, actions) in new[] { (Agent, 0, 4), (Supervision, 2, 0) })
        {
            await using var stage = new Stage();
            stage.Followups.GetMyPlanAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(plan);

            var page = stage.Open<MyFollowups>(user, "/wiedervorlagen");

            Rows(page, 1);
            Assert.Equal(links, stage.SideLinks().Count);
            Assert.Equal(actions, page.FindAll(".handgriffe button").Count);
        }
    }

    [Fact]
    public async Task A_follow_up_is_done_in_its_line()
    {
        await using var stage = new Stage();
        var item = new FollowupPlanItem("w", "Milo Varga (FIB-P-1)", "/personen/m", "Person", Now, "Nachfragen.", FollowupBucket.Today, nameof(Person), "m");
        stage.Followups.GetMyPlanAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new FollowupPlan([item], 0, false), new FollowupPlan([], 0, false));
        var page = stage.Open<MyFollowups>(Agent, "/wiedervorlagen");
        Rows(page, 1);

        await page.Find(".handgriffe .fertig").ClickAsync(new MouseEventArgs());

        await stage.Followups.Received(1).CompleteAsync("w", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        Rows(page, 0);
    }

    [Fact]
    public async Task The_backlog_starts_with_what_is_late_and_only_a_leader_hands_on()
    {
        FollowupBacklogItem Item(string id, int late, bool visible = true) => new(id, visible, visible ? $"Akte {id} (FIB-P-1)" : null,
            visible ? $"/personen/{id}" : null, visible ? "Person" : null, null, Now.AddDays(-late), late, "a", "Falke", true, null);
        var backlog = new FollowupBacklog([Item("alt", 9), Item("fremd", 2, visible: false), Item("neu", -3)], false);
        var leader = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();
        foreach (var (user, actions) in new[] { (leader, 1), (Supervision, 0) })
        {
            await using var stage = new Stage();
            stage.Followups.GetBacklogAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(backlog);

            var page = stage.Open<FollowupBacklogPage>(user, "/wiedervorlagen/rueckstand");

            Rows(page, 2);
            Assert.Equal(["Akte alt", "Akte nicht einsehbar"], page.FindAll(".zeile .name").Select(n => n.TextContent.Trim()));
            Assert.Equal(actions, page.FindAll(".handgriffe button").Count);
            Assert.Equal(["/wiedervorlagen", "/wiedervorlagen/rueckstand"], stage.SideLinks());
        }
    }

    [Fact]
    public async Task A_refused_backlog_shows_the_reason_and_no_row()
    {
        await using var stage = new Stage();
        stage.Followups.GetBacklogAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<FollowupBacklog>(new UnauthorizedAccessException("Nur für die Führung.")));

        var page = stage.Open<FollowupBacklogPage>(Agent, "/wiedervorlagen/rueckstand");

        page.WaitForAssertion(() => Assert.Equal("Nur für die Führung.", page.Find("[role=alert]").TextContent.Trim()));
        Assert.Empty(page.FindAll(".zeile"));
    }

    // ---------- followed records ----------

    private static List<FollowedRecord> Followed() =>
    [
        new(nameof(Person), "p", "Milo Varga (FIB-P-1)", "/personen/p", Now.AddDays(-9), true),
        new(nameof(Faction), "f", "(nicht mehr zugänglich)", null, Now.AddDays(-2), false),
    ];

    [Fact]
    public async Task What_changed_stands_first_and_one_question_to_the_inbox_is_enough()
    {
        await using var stage = new Stage();
        stage.Watchlist.GetFollowedResolvedAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Followed());
        stage.Notifications.GetInboxAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<NotificationInboxQuery>(), Arg.Any<CancellationToken>())
            .Returns(new NotificationInboxPage([new Notification { Id = "n", Type = NotificationType.RecordModified, Href = "/personen/p", CreatedAt = Now.AddHours(-1) }], 1, 1, 1));

        var page = stage.Open<MyBeobachteten>(Agent, "/watchlist");

        Rows(page, 2);
        Assert.Equal(["Milo Varga", "Nicht mehr zugänglich"], page.FindAll(".zeile .name").Select(n => n.TextContent.Trim()));
        await stage.Notifications.Received(1).GetInboxAsync(Arg.Any<ClaimsPrincipal>(),
            Arg.Is<NotificationInboxQuery>(q => q.OnlyUnread && q.Types.Single() == NotificationType.RecordModified), Arg.Any<CancellationToken>());
        // a score only for a record the viewer may open
        await stage.Trends.Received(1).GetSparklinesAsync(nameof(Person), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await stage.Trends.DidNotReceive().GetSparklinesAsync(nameof(Faction), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<int>(), Arg.Any<CancellationToken>());

        await page.Find(".handgriffe .fertig").ClickAsync(new MouseEventArgs());
        await stage.Notifications.Received(1).AsReadMarkAsync("n", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_partner_follows_without_scores_and_without_the_inbox_of_the_house()
    {
        await using var stage = new Stage();
        stage.Watchlist.GetFollowedResolvedAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(Followed());

        var page = stage.Open<MyBeobachteten>(Partner, "/watchlist");

        Rows(page, 2);
        Assert.Equal("Welchen Akten folgen Sie?", page.Find("h1").TextContent);
        await stage.Notifications.DidNotReceiveWithAnyArgs().GetInboxAsync(default!, default!, default);
        await stage.Trends.DidNotReceiveWithAnyArgs().GetSparklinesAsync(default!, default!, default, default);
        await page.FindAll(".handgriffe button")[0].ClickAsync(new MouseEventArgs());
        await stage.Watchlist.ReceivedWithAnyArgs(1).UnfollowAsync(default!, default!, default!, default);
    }
}
