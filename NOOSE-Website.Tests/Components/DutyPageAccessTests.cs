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

        Rows(page, 1);
        // an account that takes no tests is not led to a page without any
        Assert.Equal(["/tests?tab=korrektur", "/tests?tab=katalog"], stage.SideLinks());
        Assert.Empty(page.FindAll(".menu, .knopf"));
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
    public async Task Who_corrects_sees_the_waiting_hand_ins_beside_the_own_tests_but_not_the_own_attempt()
    {
        await using var stage = new Stage();
        stage.Tests.GetOverviewAsync(AgentTestFilter.ZuKorrigieren, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new List<AgentTestRow> { Waiting("x"), Waiting("own", "me") });

        var page = stage.Open<TestsPage>(Hrb, "/tests");

        page.WaitForAssertion(() => Assert.Equal("Was steht an?", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        Assert.Equal("/tests/korrektur/x", Assert.Single(page.FindAll(".wartet .eintrag")).GetAttribute("href"));
        Assert.EndsWith("Eine Abgabe wartet auf deine Punkte.", page.Find(".kern").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_administration_assigns_and_withdraws_but_not_the_own_attempt()
    {
        await using var stage = new Stage();
        stage.Tests.GetOverviewAsync(AgentTestFilter.ZuKorrigieren, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { Waiting("x"), Waiting("own", "me") });

        var page = stage.Open<TestDeskPage>(Hrb, "/tests?tab=korrektur", ("Pages", TestPages.Pages(TestPages.Grading, Hrb)), ("User", Hrb));

        Rows(page, 2);
        Assert.Single(page.FindAll(".zeilen .menu"));
        Assert.Contains(page.FindAll(".knopf"), b => b.TextContent.Contains("Test zuweisen", StringComparison.Ordinal));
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
    public async Task The_next_test_stands_large_with_one_action_and_the_finished_ones_below()
    {
        await using var stage = new Stage();
        var open = new AgentTestRow("o", "me", "Ich", "t", "Funk im Einsatz", Now.AddDays(-3), "Luchs", Now.AddDays(3), null, null, null, false, 20, null, null, null, null);
        var done = open with { AssignmentId = "d", TestTitle = "Umgang mit Quellen", StartedAt = Now.AddDays(-9), CompletedAt = Now.AddDays(-9), GradedAt = Now.AddDays(-8), Points = 6, MaxPoints = 7, Passed = true };
        stage.Tests.GetMineAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(new List<AgentTestRow> { open, done });

        var page = stage.Open<OwnTestsPage>(Agent, "/tests", ("Pages", TestPages.Pages(TestPages.Mine, Agent)), ("User", Agent));

        page.WaitForAssertion(() => Assert.Equal("Funk im Einsatz", page.Find(".naechstes .was").TextContent), TimeSpan.FromSeconds(10));
        var action = Assert.Single(page.FindAll(".knopf"));
        Assert.Equal("Beginnen", action.TextContent.Trim());
        Assert.Equal("/tests/o", action.GetAttribute("href"));
        Assert.Equal("86 %, bestanden", Assert.Single(page.FindAll(".knapp .m")).TextContent);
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

    [Fact]
    public async Task Every_question_stands_in_one_line_and_opens_in_place()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        page.WaitForAssertion(() => Assert.Equal("Specht", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        Assert.Equal("Eine Antwort braucht noch deine Punkte.", page.Find(".kern").TextContent);

        // what still needs points stands first and is marked
        Assert.Equal(["Braucht deine Punkte", "Schon bewertet"], page.FindAll(".testbogen h2").Select(h => h.TextContent));
        Assert.Equal(["Der Kanal ist gestört. Was tust du?", "Bestätigst du jeden Funkspruch?"], page.FindAll(".bogenzeilen .t").Select(t => t.TextContent));
        Assert.Equal(["Offen", "Falsch"], page.FindAll(".bogenzeilen .urteil").Select(u => u.TextContent.Trim()));
        Assert.Contains("alarm", page.Find(".bogenzeilen .urteil").ClassName, StringComparison.Ordinal);
        Assert.Equal(["bis 4", "0 von 2"], page.FindAll(".bogenzeilen .wertung").Select(u => u.TextContent));
        Assert.Equal("0 von 6", page.Find(".summe b").TextContent);
        Assert.Empty(page.FindAll(".loesung"));

        await page.FindAll(".knopf").Single(b => b.TextContent.Trim() == "Punkte vergeben").ClickAsync(new MouseEventArgs());

        Assert.Equal("Specht", page.Find("h1").TextContent);
        Assert.Equal("true", page.Find(".bogenzeilen .eintrag").GetAttribute("aria-expanded"));
        Assert.Equal("Ausweichkanal kommt vor", string.Join(' ', page.Find(".stichworte .da").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.Contains("fehlt", page.Find(".stichworte li:not(.da)").TextContent, StringComparison.Ordinal);
        await page.FindAll(".noten button").Single(b => b.TextContent == "3").ClickAsync(new MouseEventArgs());
        await stage.Tests.Received(1).SetAwardedPointsAsync("x", "q2", 3, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_right_answer_the_tick_and_the_slip_each_have_a_mark_and_a_word()
    {
        await using var stage = Correction();
        var page = stage.Open<TestGrade>(Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".bogenzeilen .eintrag").Count), TimeSpan.FromSeconds(10));

        await page.FindAll(".bogenzeilen .eintrag")[1].ClickAsync(new MouseEventArgs());

        Assert.Equal("Falsch beantwortet.", page.Find(".urteilssatz").TextContent);
        var right = Assert.Single(page.FindAll(".antwortbild .gilt"));
        Assert.Equal("Ja", right.QuerySelector(".a")!.TextContent);
        Assert.Equal("Richtig", right.QuerySelector("b")!.TextContent.Trim());
        Assert.NotNull(right.QuerySelector("svg circle"));
        Assert.DoesNotContain("gesetzt", right.ClassName, StringComparison.Ordinal);
        var slip = Assert.Single(page.FindAll(".antwortbild .daneben.gesetzt"));
        Assert.Equal("Nein", slip.QuerySelector(".a")!.TextContent);
        Assert.Contains("Angekreuzt", slip.TextContent, StringComparison.Ordinal);
        Assert.Equal("Falsch", slip.QuerySelector("b")!.TextContent.Trim());

        // all at once, as the sheet used to be
        await page.FindAll("button").Single(b => b.TextContent.Trim() == "Alle aufklappen").ClickAsync(new MouseEventArgs());
        Assert.Equal(2, page.FindAll(".loesung").Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Who_only_reads_and_whose_own_test_it_is_gives_no_points(bool supervision)
    {
        await using var stage = Correction(supervision ? "a1" : "me");
        var page = stage.Open<TestGrade>(supervision ? Supervision : Hrb, "/tests/korrektur/x", ("AssignmentId", "x"));
        page.WaitForAssertion(() => Assert.Equal("Specht", page.Find("h1").TextContent), TimeSpan.FromSeconds(10));
        Assert.Empty(page.FindAll(".menu"));

        await page.FindAll(".knopf").Single(b => b.TextContent.Trim() == "Alle aufklappen").ClickAsync(new MouseEventArgs());

        Assert.Equal(2, page.FindAll(".loesung").Count);
        Assert.Empty(page.FindAll(".noten"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Contains("abschließen", StringComparison.Ordinal));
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
