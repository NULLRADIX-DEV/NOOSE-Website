using System.Security.Claims;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>The words around the model's words and the page of the own quota.</summary>
public sealed class FibiModelTests
{
    private static readonly DateTime Asked = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    private static LlmQuotaStatus Status(long used = 8_800, long daily = 0, long today = 0, bool own = false)
        => new("me", "Falke", Rank.SpecialAgent, 2026, 52, 40_000, 40_000, 0, 10_000, used, 25, own, daily, today);

    private static NooseiChatMessage Answer(IReadOnlyList<NooseiSource>? sources = null, IReadOnlyList<NooseiToolUse>? tools = null, long? tokens = 1240)
        => new("a", false, "Text", "<p>Text</p>", Asked, false, tokens, sources ?? [], tools ?? []);

    private static LlmRequestRow Request(string id, long tokens, bool success = true)
        => new(id, Asked, "Falke", LlmFeature.Chat, null, null, 0, 0, 0, tokens, 1.5m, 900, 1, success, success ? null : "x", false, null);

    // ---- around an answer ----

    [Fact]
    public void The_steps_and_the_price_are_one_quiet_line()
    {
        IReadOnlyList<NooseiToolUse> tools = [new("suche_akten", 1), new("lies_akte", 3)];

        Assert.Equal("Vier Schritte, 1.240 Token", FibiWords.Effort(Answer(tools: tools), gifted: false));
        Assert.Equal("Vier Schritte, geschenkt", FibiWords.Effort(Answer(tools: tools), gifted: true));
        Assert.Equal("1.240 Token", FibiWords.Effort(Answer(), gifted: false));
        Assert.Null(FibiWords.Effort(Answer(tokens: null), gifted: false));
        Assert.Equal("Akte gelesen, dreimal", FibiWords.Step(tools[1]));
        Assert.Equal("Aktensuche", FibiWords.Step(tools[0]));
    }

    [Fact]
    public void Every_reservation_about_an_answer_is_said()
    {
        Assert.Empty(FibiWords.Caveats(Answer()));

        var said = FibiWords.Caveats(Answer() with { Truncated = true, Degraded = true, UnsupportedNote = "Nicht belegt: FIB-V-1 — kein Beleg." });

        Assert.Equal(3, said.Count);
        Assert.Contains("FIB-V-1", said[2]);
        Assert.DoesNotContain("—", string.Concat(said));
    }

    [Fact]
    public void Follow_ups_name_only_records_the_answer_read()
    {
        var answer = Answer([new(nameof(Person), "m", "Milo Varga")]);

        Assert.All(FibiWords.FollowUps(answer, legal: false), q => Assert.Contains("Milo Varga", q));
        Assert.Single(FibiWords.FollowUps(answer, legal: true));
        Assert.Empty(FibiWords.FollowUps(Answer(), legal: false));
        Assert.Empty(FibiWords.FollowUps(null, legal: false));
        Assert.Empty(FibiWords.FollowUps(NooseiChatMessage.FromAgent("Frage"), legal: false));
    }

    [Fact]
    public void Three_openers_stand_in_an_empty_conversation()
    {
        Assert.Equal(3, FibiWords.Openers.Count);
        Assert.Equal(3, FibiWords.LegalOpeners.Count);
    }

    [Fact]
    public void The_side_list_leads_to_the_two_pages()
    {
        var links = Assert.Single(FibiWords.Pages(quota: true)).Links;

        Assert.Equal(["/ki-assistent", "/ki-assistent?tab=kontingent"], links.Select(l => l.Href));
        Assert.Equal([false, true], links.Select(l => l.Current));
        Assert.Contains(FibiWords.QuotaTab, MergedPageSections.BySiblings["/ki-assistent"]);
    }

    // ---- who may ask ----

    public static TheoryData<string, LlmFeature, bool> Askers => new()
    {
        { "agent", LlmFeature.Chat, true },
        { "agent", LlmFeature.LegalChat, false },
        { "partner", LlmFeature.LegalChat, true },
        { "partner", LlmFeature.Chat, false },
        { "reader", LlmFeature.Chat, false },
        { "demo", LlmFeature.Chat, false },
    };

    [Theory]
    [MemberData(nameof(Askers))]
    public void The_page_and_the_service_agree_on_who_may_ask(string who, LlmFeature feature, bool may)
    {
        var builder = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director);
        ClaimsPrincipal user = who switch
        {
            "partner" => builder.AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build(),
            "reader" => builder.AsTeamLead().Build(),
            "demo" => builder.AsDemo().Build(),
            _ => builder.Build(),
        };

        Assert.Equal(may, Permission.MayUseLlm(user, feature));
        Assert.Equal(may, Record.Exception(() => Permission.RequireLlmUse(user, feature)) is null);
    }

    [Fact]
    public void A_closed_field_says_why_and_what_helps()
    {
        Assert.Null(FibiWords.Closed(true, true, Status()));
        Assert.Null(FibiWords.Closed(true, true, null));
        Assert.Contains("In deiner Rolle", FibiWords.Closed(false, false, Status(90_000)));
        Assert.Contains("nicht eingerichtet", FibiWords.Closed(true, false, null));

        var empty = FibiWords.Closed(true, true, Status(50_000))!;
        Assert.StartsWith("Dein Kontingent ist aufgebraucht. Neues gibt es ab Montag, ", empty);
        Assert.Contains("Atze", empty);
        var today = FibiWords.Closed(true, true, Status(8_800, daily: 5_000, today: 5_000))!;
        Assert.Contains("5.000 Token verbraucht", today);
        Assert.Contains("41.200", today);
    }

    [Fact]
    public void What_is_left_is_a_figure_of_tokens()
    {
        Assert.Equal("Noch 41.200 Token übrig", FibiWords.Left(Status()));
        Assert.Equal("Nur noch 1.000 Token übrig", FibiWords.Left(Status(49_000)));
        Assert.Equal("Nur noch 0 Token übrig", FibiWords.Left(Status(60_000)));
    }

    [Fact]
    public void A_proposal_says_what_became_of_it()
    {
        var proposal = new NooseiProposal("v", NooseiProposalKind.Watch, "Akte beobachten", [], new NooseiProposalArgs());

        Assert.Equal("Vorschlag", FibiWords.State(proposal));
        Assert.StartsWith("Übernommen am 20.12.2026", FibiWords.State(proposal with { State = NooseiProposalState.Executed, DecidedAt = Asked }));
        Assert.Equal("Verworfen", FibiWords.State(proposal with { State = NooseiProposalState.Dismissed }));
    }

    // ---- the quota ----

    [Fact]
    public void The_quota_is_a_sentence_and_a_glass()
    {
        var view = FibiInsights.Of(Status(daily: 5_000, today: 1_200), [], []);

        Assert.Equal(["woche", "wochen", "anfragen"], view.Topics.Select(t => t.Key));
        var week = view.Topics[0];
        Assert.StartsWith("Von 50.000 Token dieser Woche sind noch 41.200 übrig.", week.Sentence);
        Assert.Equal(["8.800", "1.200", "40.000", "10.000"], week.Rows.Select(r => r.Figure));
        Assert.All(week.Rows, r => Assert.NotNull(r.Scene));
        Assert.Equal("nach Dienstgrad", week.Rows[2].End);
        Assert.Equal("für dich gesetzt", FibiInsights.Of(Status(own: true), [], []).Topics[0].Rows[1].End);
        // zero is a sentence
        Assert.Equal("Du hast FIBI noch nicht gefragt.", view.Topics[2].Sentence);
        Assert.Empty(view.Topics[1].Rows);
    }

    [Fact]
    public void An_empty_and_a_day_empty_quota_say_when_it_goes_on()
    {
        Assert.StartsWith("Dein Kontingent ist aufgebraucht. Neues gibt es ab Montag, ", FibiInsights.Of(Status(50_000), [], []).Topics[0].Sentence);
        Assert.StartsWith("Für heute ist dein Anteil verbraucht", FibiInsights.Of(Status(daily: 5_000, today: 5_000), [], []).Topics[0].Sentence);
    }

    [Fact]
    public void Weeks_and_requests_come_with_their_drawings()
    {
        IReadOnlyList<LlmWeekPoint> weeks = [new(2026, 51, Asked.AddDays(-7), 12_000, 50_000), new(2026, 52, Asked, 8_800, 50_000)];
        var requests = Enumerable.Range(0, 9).Select(i => Request($"r{i}", 100, i != 2)).ToList();

        var view = FibiInsights.Of(Status(), weeks, requests);

        Assert.Equal("Am meisten hast du in KW 51 gefragt: 12.000 Token.", view.Topics[1].Sentence);
        Assert.Equal("Deine letzten neun Anfragen haben 900 Token gekostet. Eine davon ging schief.", view.Topics[2].Sentence);
        Assert.Equal(9, view.Topics[2].Rows.Count);
        Assert.Equal(2, view.Topics[2].Pages);
        Assert.StartsWith("Fehler", view.Topics[2].Rows[2].End);
        // tokens only, never the price
        Assert.DoesNotContain(view.Topics.SelectMany(t => t.Rows), r => r.Figure.Contains("1,5", StringComparison.Ordinal));
    }
}
