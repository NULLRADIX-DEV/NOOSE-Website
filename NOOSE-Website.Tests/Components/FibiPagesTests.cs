using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Ki.Shared;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The conversation with FIBI and the own quota, with the model replaced by prepared answers.</summary>
public sealed class FibiPagesTests
{
    private static readonly ClaimsPrincipal Writer = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build();

    private static readonly DateTime Asked = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);
    private static readonly LlmQuotaStatus Plenty = new("me", "Falke", Rank.SpecialAgent, 2026, 52, 40_000, 40_000, 0, 10_000, 8_800, 25, false);
    private static readonly LlmQuotaStatus Spent = Plenty with { Consumed = 50_000 };

    private static readonly NooseiProposal Watch = new("v1", NooseiProposalKind.Watch, "Akte beobachten",
        [new("Akte", "Milo Varga"), new("Grund", "Fährt nachts")], new NooseiProposalArgs { EntityType = nameof(Person), EntityId = "m" });

    private static NooseiChatMessage Answer(string id, string text, params NooseiSource[] sources)
        => new(id, false, text, MarkdownRenderer.ToSafeHtml(text), Asked, false, 1240, sources, [new NooseiToolUse("lies_akte", 2)]);

    private static NooseiChatMessage Question(string text) => NooseiChatMessage.FromAgent(text);

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public INooseiChatService Chat { get; } = Substitute.For<INooseiChatService>();
        public INooseiProposalExecutor Proposals { get; } = Substitute.For<INooseiProposalExecutor>();
        public IPersonListInsightService People { get; } = Substitute.For<IPersonListInsightService>();
        public ILlmQuotaService Quota { get; } = Substitute.For<ILlmQuotaService>();
        public ILlmRequestLogService Log { get; } = Substitute.For<ILlmRequestLogService>();
        public ShellPageState Shell { get; } = new();
        public List<string> Questions { get; } = [];
        public List<string?> Conversations { get; } = [];
        public Queue<Func<IProgress<string>?, CancellationToken, Task<NooseiTurn>>> Replies { get; } = new();

        public Stage(LlmQuotaStatus? quota = null, params NooseiChatMessage[] stored)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.ComponentFactories.AddStub<MentionInput>();
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Chat);
            Context.Services.AddSingleton(Proposals);
            Context.Services.AddSingleton(Quota);
            Context.Services.AddSingleton(Log);
            Context.Services.AddSingleton(People);
            Context.Services.AddSingleton(Substitute.For<IClaudeGiftService>());
            Context.Services.AddSingleton(Substitute.For<IMentionService>());
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            People.GetExtrasAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<string, PersonRowExtras>());
            Chat.IsConfigured.Returns(true);
            Quota.GetStatusAsync("me", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(quota ?? Plenty);
            Chat.GetConversationsAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
                .Returns(stored.Length == 0 ? [] : new List<NooseiConversationRow> { new("k", "Frühere Frage", Asked, stored.Length) });
            Chat.GetMessagesAsync("k", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(stored);
            Chat.AskAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<IProgress<string>?>(), Arg.Any<NooseiAnchor?>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    Conversations.Add(call.ArgAt<string?>(0));
                    Questions.Add(call.ArgAt<string>(1));
                    return Replies.Dequeue()(call.ArgAt<IProgress<string>?>(3), call.ArgAt<CancellationToken>(5));
                });
        }

        public void Reply(NooseiChatMessage answer, bool scopeChanged = false)
            => Replies.Enqueue((_, _) => Task.FromResult(new NooseiTurn("k", answer, Plenty, 1240, false, scopeChanged)));

        public IRenderedComponent<NooseiChatPanel> Open(ClaimsPrincipal user, string? draft = null)
            => Context.Render<NooseiChatPanel>(p => p
                .Add(x => x.Draft, draft)
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));

        /// <summary>Opens the stored conversation out of the side list.</summary>
        public async Task<IRenderedComponent<NooseiChatPanel>> ReadAsync(ClaimsPrincipal user)
        {
            var page = Open(user);
            await Context.Render(Shell.Side!).FindAll("button").Single(b => b.TextContent.Contains("Frühere Frage", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());
            page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-zeile]")));
            return page;
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static Stub<MentionInput> Field(IRenderedComponent<NooseiChatPanel> page) => page.FindComponent<Stub<MentionInput>>().Instance;

    // asking goes on while the test looks
    private static async Task<Task> AskAsync(IRenderedComponent<NooseiChatPanel> page, string text)
    {
        await page.InvokeAsync(() => Field(page).Parameters.Get(p => p.TextChanged).InvokeAsync(text));
        Task asking = Task.CompletedTask;
        await page.InvokeAsync(() => { asking = Field(page).Parameters.Get(p => p.OnSubmit).InvokeAsync(); });
        return asking;
    }

    private static List<string> Buttons(IRenderedComponent<NooseiChatPanel> page) => page.FindAll("button").Select(b => b.TextContent.Trim()).ToList();

    private static Task PressAsync(IRenderedComponent<NooseiChatPanel> page, string label)
        => page.FindAll("button").Single(b => b.TextContent.Trim() == label).ClickAsync(new MouseEventArgs());

    // ---- the empty page ----

    [Fact]
    public async Task An_empty_conversation_offers_three_openers_that_only_fill_the_field()
    {
        await using var stage = new Stage();
        var page = stage.Open(Writer);

        Assert.Equal("Was willst du wissen?", page.Find("h1").TextContent);
        Assert.Equal(3, page.FindAll(".eintrag").Count);

        await page.Find(".eintrag").ClickAsync(new MouseEventArgs());

        Assert.Equal("Was steht diese Woche an?", Field(page).Parameters.Get(p => p.Text));
        Assert.Empty(stage.Questions);
        Assert.Contains("Noch 41.200 Token übrig", page.Find(".frageleiste").TextContent);
    }

    [Fact]
    public async Task A_question_from_elsewhere_is_filled_in_and_never_sent()
    {
        await using var stage = new Stage();

        var page = stage.Open(Writer, draft: "Wer ist Ghost?");

        Assert.Equal("Wer ist Ghost?", Field(page).Parameters.Get(p => p.Text));
        Assert.Empty(stage.Questions);
    }

    [Fact]
    public async Task A_partner_gets_the_law_chat()
    {
        await using var stage = new Stage();

        var page = stage.Open(Partner);

        Assert.Equal("Was willst du nachschlagen?", page.Find("h1").TextContent);
        Assert.Contains("nur Rechtsfragen", page.Find(".frageleiste").TextContent);
        Assert.DoesNotContain("Akten", page.Find(".lead").TextContent);
    }

    // ---- an answer ----

    [Fact]
    public async Task While_it_works_the_steps_show_and_then_the_answer_with_its_records()
    {
        await using var stage = new Stage();
        IProgress<string>? progress = null;
        var done = new TaskCompletionSource<NooseiTurn>();
        stage.Replies.Enqueue((p, _) => { progress = p; return done.Task; });
        var page = stage.Open(Writer);

        var asking = await AskAsync(page, "Wer fuhr mit?");

        Assert.EndsWith("Wer fuhr mit?", page.Find(".frage").TextContent.Trim());
        Assert.Contains("Abbrechen", Buttons(page));
        progress!.Report("FIBI liest eine Akte …");
        page.WaitForAssertion(() => Assert.StartsWith("FIBI liest eine Akte", page.Find("[data-zeile=denkt] summary").TextContent));
        Assert.Contains("\"bild\":\"liest\"", page.Find(".fibi").GetAttribute("data-szene"));
        progress.Report("FIBI hat Person Milo Varga gelesen.");
        page.WaitForAssertion(() => Assert.Contains("\"namen\":[\"Person Milo Varga\"]", page.Find(".fibi").GetAttribute("data-szene")));

        done.SetResult(new NooseiTurn("k", Answer("a", "**Dante** fuhr mit.", new NooseiSource(nameof(Person), "d", "Dante Okafor"), new NooseiSource(nameof(Person), "m", "Milo Varga")), Plenty, 1240, false));
        await asking;

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-zeile=denkt]")));
        Assert.Equal("Dante", page.Find(".fibi-text strong").TextContent);
        Assert.Equal(["/personen/d", "/personen/m"], page.FindAll(".beitrag a.eintrag").Select(a => a.GetAttribute("href")));
        Assert.Equal("Zwei Schritte, 1.240 Token", page.Find(".schrittfolge summary").TextContent);
        Assert.Contains("Welche Verbindungen hat Dante Okafor?", Buttons(page));
        Assert.Contains("\"kind\":\"netz\"", page.Find(".fibi").GetAttribute("data-szene"));
        Assert.Null(Assert.Single(stage.Conversations));
    }

    [Fact]
    public async Task Stopping_says_what_it_cost_and_offers_the_question_again()
    {
        await using var stage = new Stage();
        stage.Replies.Enqueue(async (_, stop) => { await Task.Delay(Timeout.Infinite, stop); return null!; });
        var page = stage.Open(Writer);

        var asking = await AskAsync(page, "Wer fuhr mit?");
        await PressAsync(page, "Abbrechen");
        await asking;

        Assert.Contains("Bereits verbrauchte Token wurden abgerechnet.", page.Find("[role=alert]").TextContent);
        stage.Reply(Answer("a", "Dante."));
        await PressAsync(page, "Noch einmal fragen");

        Assert.Equal(["Wer fuhr mit?", "Wer fuhr mit?"], stage.Questions);
        // the question stands once
        Assert.Single(page.FindAll(".frage"));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task A_refusal_is_a_sentence_and_names_no_inner_detail()
    {
        await using var stage = new Stage();
        stage.Replies.Enqueue((_, _) => Task.FromException<NooseiTurn>(new HttpRequestException("503 from upstream model-x")));
        var page = stage.Open(Writer);

        await await AskAsync(page, "Wer fuhr mit?");

        Assert.Equal("FIBI ist derzeit nicht erreichbar.", page.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("model-x", page.Markup);
        Assert.Contains("Noch einmal fragen", Buttons(page));
    }

    [Fact]
    public async Task Changed_rights_are_said_under_the_answer()
    {
        await using var stage = new Stage();
        stage.Reply(Answer("a", "Dante."), scopeChanged: true);
        var page = stage.Open(Writer);

        await await AskAsync(page, "Wer fuhr mit?");

        Assert.Contains("Deine Rechte haben sich geändert.", page.Find(".verlauf").TextContent);
    }

    // ---- what the model wrote is untrusted ----

    [Fact]
    public async Task Model_text_and_names_never_become_markup()
    {
        const string Hostile = "<img src=x onerror=alert(1)><script>alert(1)</script> [Klick](javascript:alert(1)) <b>fett</b>";
        await using var stage = new Stage(null, Question(Hostile),
            Answer("a", Hostile, new NooseiSource("Unbekannt", "x", Hostile), new NooseiSource(nameof(Person), "m", Hostile)) with
            {
                UnsupportedNote = Hostile, Proposals = [Watch with { Title = Hostile, Lines = [new("Akte", Hostile)], Warning = Hostile }],
            },
            // an answer without rendered text is shown as text
            new NooseiChatMessage("b", false, Hostile, null, Asked, false, null, [], []));

        var page = await stage.ReadAsync(Writer);

        Assert.Empty(page.FindAll("img, script, .fibi b"));
        Assert.DoesNotContain(page.FindAll("a"), a => (a.GetAttribute("href") ?? string.Empty).Contains("javascript", StringComparison.OrdinalIgnoreCase));
        // an unknown kind leads nowhere
        Assert.Equal(["/personen/m"], page.FindAll(".beitrag a.eintrag").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task Many_records_stay_five_until_asked_for()
    {
        await using var stage = new Stage(null, Question("Wer?"),
            Answer("a", "Viele.", Enumerable.Range(0, 9).Select(i => new NooseiSource(nameof(Person), $"p{i}", $"Person {i}")).ToArray()));
        var page = await stage.ReadAsync(Writer);

        Assert.Equal(5, page.FindAll(".beitrag .eintrag").Count);
        await PressAsync(page, "4 weitere Akten");
        Assert.Equal(9, page.FindAll(".beitrag .eintrag").Count);
    }

    // ---- proposals ----

    [Fact]
    public async Task A_proposal_shows_every_value_and_writes_only_on_the_click()
    {
        await using var stage = new Stage(null, Question("Beobachte ihn"), Answer("a", "Gern.") with { Proposals = [Watch] });
        stage.Proposals.ExecuteAsync("a", "v1", Writer, Arg.Any<CancellationToken>())
            .Returns(Watch with { State = NooseiProposalState.Executed, DecidedAt = Asked, ResultHref = "/personen/m" });
        var page = await stage.ReadAsync(Writer);

        Assert.Equal(["Milo Varga", "Fährt nachts"], page.FindAll(".vorhaben dd").Select(d => d.TextContent));
        Assert.Empty(stage.Proposals.ReceivedCalls());

        await PressAsync(page, "Übernehmen");

        await stage.Proposals.Received(1).ExecuteAsync("a", "v1", Writer, Arg.Any<CancellationToken>());
        Assert.Contains("Übernommen am 20.12.2026", page.Find(".vorhaben").TextContent);
        Assert.Equal("/personen/m", page.Find(".vorhaben a").GetAttribute("href"));
        Assert.DoesNotContain("Übernehmen", Buttons(page));
    }

    [Fact]
    public async Task A_proposal_can_be_dismissed()
    {
        await using var stage = new Stage(null, Question("Beobachte ihn"), Answer("a", "Gern.") with { Proposals = [Watch] });
        stage.Proposals.DismissAsync("a", "v1", Writer, Arg.Any<CancellationToken>()).Returns(Watch with { State = NooseiProposalState.Dismissed, DecidedAt = Asked });
        var page = await stage.ReadAsync(Writer);

        await PressAsync(page, "Verwerfen");

        Assert.Contains("Verworfen am 20.12.2026", page.Find(".vorhaben").TextContent);
        await stage.Proposals.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    // ---- who may not ask ----

    [Fact]
    public async Task Who_only_reads_sees_old_answers_and_no_field()
    {
        await using var stage = new Stage(null, Question("Beobachte ihn"), Answer("a", "Gern.", new NooseiSource(nameof(Person), "m", "Milo Varga")) with { Proposals = [Watch] });

        var page = await stage.ReadAsync(Reader);

        Assert.Empty(page.FindComponents<Stub<MentionInput>>());
        Assert.Contains("In deiner Rolle antwortet FIBI nicht.", page.Find(".frageleiste").TextContent);
        // the reservation stays without a field
        Assert.Contains("FIBI kann sich irren", page.Find(".frageleiste").TextContent);
        Assert.Empty(new[] { "Übernehmen", "Verwerfen", "Umbenennen", "Endgültig löschen" }.Intersect(Buttons(page)));
        Assert.Empty(page.FindAll(".nachfragen"));
    }

    [Fact]
    public async Task An_empty_quota_replaces_the_field_with_a_sentence()
    {
        await using var stage = new Stage(Spent);

        var page = stage.Open(Writer);

        Assert.Empty(page.FindComponents<Stub<MentionInput>>());
        Assert.StartsWith("Dein Kontingent ist aufgebraucht.", page.Find(".frageleiste .kern").TextContent);
        Assert.Empty(page.FindAll(".eintrag"));
    }

    [Fact]
    public async Task Without_a_setup_the_page_says_so_and_asks_no_quota()
    {
        await using var stage = new Stage();
        stage.Chat.IsConfigured.Returns(false);

        var page = stage.Open(Writer);

        Assert.Contains("nicht eingerichtet", page.Find(".frageleiste").TextContent);
        await stage.Quota.DidNotReceive().GetStatusAsync(Arg.Any<string>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    // ---- the quota ----

    private static IRenderedComponent<NooseiQuotaPanel> OpenQuota(Stage stage)
        => stage.Context.Render<NooseiQuotaPanel>(p => p
            .AddCascadingValue(Task.FromResult(new AuthenticationState(Writer)))
            .AddCascadingValue(stage.Shell));

    [Fact]
    public async Task The_quota_asks_for_the_viewer_alone_and_shows_a_sentence()
    {
        await using var stage = new Stage();
        stage.Log.GetWeeklyTrendAsync("me", Writer, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<LlmWeekPoint>());
        stage.Log.GetOwnAsync(Writer, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<LlmRequestRow>());

        var page = OpenQuota(stage);

        page.WaitForAssertion(() => Assert.Equal("Wie viel darfst du noch fragen?", page.Find("h1").TextContent));
        Assert.StartsWith("Von 50.000 Token dieser Woche sind noch 41.200 übrig.", page.Find(".kern").TextContent);
        await stage.Quota.Received(1).GetStatusAsync("me", Writer, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_quota_that_cannot_be_read_says_so()
    {
        await using var stage = new Stage();
        stage.Quota.GetStatusAsync("me", Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<LlmQuotaStatus>(new TimeoutException("db-server-7")));

        var page = OpenQuota(stage);

        page.WaitForAssertion(() => Assert.Equal("FIBI ist derzeit nicht erreichbar.", page.Find("[role=alert]").TextContent));
        Assert.DoesNotContain("db-server-7", page.Markup);
    }
}
