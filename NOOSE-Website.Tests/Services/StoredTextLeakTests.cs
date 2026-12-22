using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Llm.Tools;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Services.Search.Providers;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>Text about records that was stored once and is read back later, by its owner or by somebody else.</summary>
public sealed class StoredTextLeakTests
{
    private static ClaimsPrincipal SectionChief(string id = "sc")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SectionChief).Build();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent("board").WithRank(Rank.Director).Build();

    private static JsonElement Args(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // ---- request log ----

    private static LlmRequestLogService Log(SqliteTestContext ctx) => new(ctx.Factory, Substitute.For<ILlmQuotaService>());

    private static void SeedLog(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(Seed.Agent("sc", Rank.SectionChief), Seed.Agent("board", Rank.Director));
        db.People.Add(Seed.Person("p-eap", "Emil Eapwald"));
        foreach (var agent in new[] { "sc", "board" })
        {
            db.LlmRequests.Add(new LlmRequestLog
            {
                Id = "r-" + agent, AgentId = agent, CreatedAt = DateTime.UtcNow, Feature = LlmFeature.Chat, QuotaTokens = 100,
                Prompt = "Wer ist Emil Eapwald?", Answer = "Emil Eapwald führt die Ballas.", Success = true,
                ContextRefsJson = JsonSerializer.Serialize(new[] { new LlmContextRef("Person", "p-eap", "Emil Eapwald") }),
            });
        }
        db.SaveChanges();
    }

    [Fact]
    public async Task The_request_log_gives_leadership_the_figures_and_only_the_board_foreign_text()
    {
        using var ctx = new SqliteTestContext();
        SeedLog(ctx);
        var log = Log(ctx);

        Assert.Equal(2, (await log.QueryAsync(new LlmRequestFilter(), SectionChief())).TotalCount);
        var foreign = (await log.GetAsync("r-board", SectionChief()))!;
        Assert.True(foreign.TextWithheld);
        Assert.Equal(100, foreign.Row.QuotaTokens);
        Assert.DoesNotContain("Eapwald", JsonSerializer.Serialize(foreign));

        var own = (await log.GetAsync("r-sc", SectionChief()))!;
        Assert.False(own.TextWithheld);
        Assert.Contains("Eapwald", own.Prompt);
        var board = (await log.GetAsync("r-sc", Board()))!;
        Assert.Contains("Eapwald", board.Answer);
        Assert.Single(board.ContextRefs);
    }

    [Fact]
    public async Task The_text_filter_of_the_request_log_is_no_oracle_for_foreign_rows()
    {
        using var ctx = new SqliteTestContext();
        SeedLog(ctx);
        var filter = new LlmRequestFilter { Text = "Eapwald" };

        var chief = await Log(ctx).QueryAsync(filter, SectionChief());
        Assert.Equal("r-sc", Assert.Single(chief.Rows).Id);
        Assert.Equal(1, chief.TotalCount);
        Assert.Equal(100, chief.TotalQuotaTokens);
        Assert.Equal(2, (await Log(ctx).QueryAsync(filter, Board())).TotalCount);
    }

    /// <summary>An answer the chat withholds is not to be read, nor confirmed, on the page next door.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_own_logged_answer_closes_with_its_record(bool listed)
    {
        using var ctx = new SqliteTestContext();
        SeedLog(ctx);
        if (!listed)
        {
            // an old row without references falls back to the names
            using var db = ctx.NewContext();
            db.LlmRequests.Single(r => r.Id == "r-sc").ContextRefsJson = null;
            db.SaveChanges();
        }
        var log = Log(ctx);
        var onlyInAnswer = new LlmRequestFilter { Text = "Ballas" };
        Assert.Contains("Ballas", (await log.GetAsync("r-sc", SectionChief()))!.Answer);
        Assert.Equal(1, (await log.QueryAsync(onlyInAnswer, SectionChief())).TotalCount);
        Assert.Single(await SearchLogAsync(ctx, "Ballas"));

        Restrict(ctx, "p-eap");

        var closed = (await log.GetAsync("r-sc", SectionChief()))!;
        Assert.Equal(NooseiChatService.WithheldAnswer, closed.Answer);
        Assert.Equal("Wer ist Emil Eapwald?", closed.Prompt);
        Assert.Empty(closed.ContextRefs);
        var page = await log.QueryAsync(onlyInAnswer, SectionChief());
        Assert.Empty(page.Rows);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(0, page.TotalQuotaTokens);
        Assert.Empty(await SearchLogAsync(ctx, "Ballas"));
        // the question is the asker's own text
        Assert.Equal(1, (await log.QueryAsync(new LlmRequestFilter { Text = "Eapwald" }, SectionChief())).TotalCount);
        Assert.Contains("Ballas", (await log.GetAsync("r-sc", Board()))!.Answer);
        Assert.Equal(2, (await log.QueryAsync(onlyInAnswer, Board())).TotalCount);
    }

    private static SearchQuery Query(string text, ClaimsPrincipal user) => new()
    {
        Text = text,
        PerCategory = 10,
        Viewer = new SearchViewer(user, ViewerScope.From(user), null, DateTime.UtcNow),
    };

    private static Task<IReadOnlyList<SearchHit>> SearchLogAsync(SqliteTestContext ctx, string text)
        => new LlmRequestLogSearchProvider(ctx.Factory).SearchAsync(Query(text, SectionChief()));

    // ---- what the evidence names ----

    /// <summary>The title of a source names its target, so an answer from it has to close with the target.</summary>
    [Fact]
    public async Task A_source_notes_the_record_it_points_at_on_every_way_to_fibi()
    {
        using var ctx = new SqliteTestContext();
        SeedFaction(ctx);
        using (var db = ctx.NewContext())
        {
            db.Sources.Add(new Source
            {
                Id = "s1", Type = SourceType.Internal, EntityType = nameof(Faction), EntityId = "fac",
                TargetType = nameof(Person), TargetId = "p-rap", Title = "Akte Rosa Rapfeld",
            });
            db.SaveChanges();
        }
        var agent = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();
        var scope = ViewerScope.From(agent);
        var target = new RecordRef(nameof(Person), "p-rap");
        var ways = new Dictionary<string, Func<Task>>
        {
            ["Quellen"] = () => new SourceService(ctx.Factory, Substitute.For<ISourcesStorageService>(), Substitute.For<INotificationService>())
                .GetForRecordAsync(nameof(Faction), "fac", scope),
            ["Verlauf"] = () => new TimelineService(ctx.Factory).GetTimelineAsync(nameof(Faction), "fac", agent),
            ["Suche"] = () => new SourceSearchProvider(ctx.Factory).SearchAsync(Query("Rapfeld", agent)),
        };

        foreach (var (name, read) in ways)
        {
            Assert.True((await NamedAsync(read)).Contains(target), name);
        }

        // a hidden target is not printed, so it closes nothing
        Restrict(ctx, "p-rap");
        foreach (var (name, read) in ways)
        {
            Assert.False((await NamedAsync(read)).Contains(target), name);
        }
    }

    private static async Task<IReadOnlyList<RecordRef>> NamedAsync(Func<Task> read)
    {
        using var named = NamedRecords.Collect();
        await read();
        return named.ToList();
    }

    // ---- chat ----

    /// <summary>A chat whose model opens the faction file and then answers with a nickname.</summary>
    private static NooseiChatService Chat(SqliteTestContext ctx, List<IReadOnlyList<LlmMessage>> sent, bool readsFile = true, int turns = 8)
    {
        var gateway = Substitute.For<INooseiGateway>();
        gateway.IsConfigured.Returns(true);
        gateway.AskAsync(Arg.Any<NooseiCall>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(async info =>
        {
            var call = info.Arg<NooseiCall>();
            sent.Add(call.Messages);
            if (readsFile && sent.Count == 1)
            {
                var outcome = await call.ToolExecutor!(new LlmToolCall("c1", "lies_akte", """{"typ":"Fraktion","id":"fac"}"""), default);
                Assert.Contains("Rosa Rapfeld", outcome.Text);
            }
            return new NooseiAnswer("Dort führt die Rosi.", LlmUsage.Empty,
                new LlmQuotaCharge(1, 0m, LlmQuotaStatus.Empty, null, true), 1, [.. call.Messages], false);
        });
        var settings = Substitute.For<INooseiSettingsService>();
        settings.GetAddendumAsync(Arg.Any<CancellationToken>()).Returns((string?)null);
        return new NooseiChatService(ctx.Factory, gateway, settings,
            new NooseiToolRegistry([new ReadRecordTool(ctx.Factory, Substitute.For<IAccessLogService>())]),
            Options.Create(new LlmOptions { HistoryTurns = turns }), NullLogger<NooseiChatService>.Instance);
    }

    private static void SeedFaction(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent("a", Rank.SpecialAgent));
        db.Factions.Add(Seed.Faction("fac", "Ballas"));
        db.People.Add(Seed.Person("p-rap", "Rosa Rapfeld"));
        db.FactionMembers.Add(new FactionMember { FactionId = "fac", PersonId = "p-rap", IsLead = true });
        db.SaveChanges();
    }

    private static void Restrict(SqliteTestContext ctx, string personId)
    {
        using var db = ctx.NewContext();
        db.People.Single(p => p.Id == personId).SecrecyLevel = DocumentClassification.Tru;
        db.SaveChanges();
    }

    [Fact]
    public async Task An_answer_closes_with_a_record_its_tool_result_named_even_without_the_name_in_it()
    {
        using var ctx = new SqliteTestContext();
        SeedFaction(ctx);
        var sent = new List<IReadOnlyList<LlmMessage>>();
        var chat = Chat(ctx, sent);
        var agent = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();
        var id = (await chat.AskAsync(null, "Wer führt die Ballas?", agent)).ConversationId;
        Assert.Equal("Dort führt die Rosi.", (await chat.GetMessagesAsync(id, agent))[1].Text);

        Restrict(ctx, "p-rap");

        var closed = await chat.GetMessagesAsync(id, agent);
        Assert.Equal("Wer führt die Ballas?", closed[0].Text);
        Assert.Equal(NooseiChatService.WithheldAnswer, closed[1].Text);
        Assert.Empty(closed[1].Sources);
        // the holder of the program still reads it, and the stored row is untouched
        var cleared = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).AsTru().Build();
        Assert.Equal("Dort führt die Rosi.", (await chat.GetMessagesAsync(id, cleared))[1].Text);

        await chat.AskAsync(id, "Und seit wann?", agent);
        Assert.DoesNotContain(sent[1], m => m.Content?.Contains("Rosi") == true || m.Content?.Contains("Rapfeld") == true);
    }

    [Fact]
    public async Task A_follow_up_inherits_the_sources_of_the_turns_it_was_given()
    {
        using var ctx = new SqliteTestContext();
        SeedFaction(ctx);
        var chat = Chat(ctx, []);
        var agent = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();
        var id = (await chat.AskAsync(null, "Wer führt die Ballas?", agent)).ConversationId;
        await chat.AskAsync(id, "Noch einmal bitte.", agent);

        Restrict(ctx, "p-rap");

        var texts = (await chat.GetMessagesAsync(id, agent)).Where(m => !m.FromUser).Select(m => m.Text);
        Assert.All(texts, t => Assert.Equal(NooseiChatService.WithheldAnswer, t));
    }

    /// <summary>With one turn of history the third question never sees the first answer, so it stays readable.</summary>
    [Theory]
    [InlineData(1, "Dort führt die Rosi.")]
    [InlineData(8, NooseiChatService.WithheldAnswer)]
    public async Task Only_the_own_records_of_the_turns_sent_along_are_inherited(int turns, string third)
    {
        using var ctx = new SqliteTestContext();
        SeedFaction(ctx);
        var chat = Chat(ctx, [], turns: turns);
        var agent = ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build();
        var id = (await chat.AskAsync(null, "Wer führt die Ballas?", agent)).ConversationId;
        await chat.AskAsync(id, "Noch einmal bitte.", agent);
        await chat.AskAsync(id, "Und sonst?", agent);

        using (var db = ctx.NewContext())
        {
            var second = NooseiSources.Parse(db.NooseiMessages.Where(m => m.ConversationId == id && m.Role == "assistant")
                .OrderBy(m => m.Sequence).Select(m => m.SourcesJson).ToList()[1]);
            Assert.Empty(second.Read);
            Assert.Contains(new RecordRef(nameof(Person), "p-rap"), second.Inherited!);
        }

        Restrict(ctx, "p-rap");

        var texts = (await chat.GetMessagesAsync(id, agent)).Where(m => !m.FromUser).Select(m => m.Text).ToList();
        Assert.Equal([NooseiChatService.WithheldAnswer, NooseiChatService.WithheldAnswer, third], texts);
    }

    [Fact]
    public async Task A_source_list_from_before_the_split_stays_readable()
    {
        using var ctx = new SqliteTestContext();
        SeedHidden(ctx);

        Assert.Equal(NooseiChatService.WithheldAnswer, await OldAnswerAsync(ctx, "Dazu gibt es eine Akte.",
            """{"Chips":[],"Read":[{"Type":"Person","Id":"p-eap"}],"Complete":true}"""));
    }

    private static async Task<string> OldAnswerAsync(SqliteTestContext ctx, string answer, string? sources = null)
    {
        await using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent("a", Rank.SpecialAgent));
        db.NooseiConversations.Add(new NooseiConversation { Id = "c", AgentId = "a", Title = "Alt", LastMessageAt = DateTime.UtcNow });
        db.NooseiMessages.Add(new NooseiMessage { ConversationId = "c", Sequence = 1, Role = "user", Content = "Frage" });
        db.NooseiMessages.Add(new NooseiMessage { ConversationId = "c", Sequence = 2, Role = "assistant", Content = answer, SourcesJson = sources });
        await db.SaveChangesAsync();
        return (await Chat(ctx, []).GetMessagesAsync("c", ClaimsPrincipalBuilder.Agent("a").WithRank(Rank.SpecialAgent).Build()))[1].Text;
    }

    private static void SeedHidden(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.People.Add(Seed.Person("p-eap", "Emil Eapwald", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.People.Add(Seed.Person("p-one", "Unbekannt", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.People.Add(Seed.Person("p-paul", "Paul", p => p.SecrecyLevel = DocumentClassification.Leadership));
        db.Factions.Add(Seed.Faction("f-eap", "Vagos", f => f.SecrecyLevel = DocumentClassification.Leadership));
        db.Documents.Add(new Document { Id = "d-eap", Title = "Protokoll", SecrecyLevel = DocumentClassification.Leadership });
        db.Documents.Add(new Document { Id = "d-eap2", Title = "Nachtfalke", SecrecyLevel = DocumentClassification.Leadership });
        db.SaveChanges();
    }

    [Theory]
    [InlineData("Das war Emil Eapwald.", true)]
    [InlineData("Das steht in Emil Eapwalds Akte.", true)]
    [InlineData("Emil Eapwalder ist jemand anderes.", false)]
    [InlineData("Die Vagos stecken dahinter.", true)]
    [InlineData("Das Protokoll nennt Paul Meier, der Täter ist Unbekannt.", false)]
    [InlineData("Der Nachtfalke flog vorbei.", false)]
    public async Task An_answer_without_a_source_list_is_searched_for_specific_names(string answer, bool closed)
    {
        using var ctx = new SqliteTestContext();
        SeedHidden(ctx);

        Assert.Equal(closed ? NooseiChatService.WithheldAnswer : answer, await OldAnswerAsync(ctx, answer));
    }

    [Fact]
    public async Task The_chips_of_an_older_answer_are_an_exact_signal_too()
    {
        using var ctx = new SqliteTestContext();
        SeedHidden(ctx);

        Assert.Equal(NooseiChatService.WithheldAnswer,
            await OldAnswerAsync(ctx, "Dazu gibt es eine Akte.", """[{"Type":"Person","Id":"p-eap","Name":"Emil Eapwald"}]"""));
    }

    [Fact]
    public async Task A_complete_source_list_outranks_a_namesake()
    {
        using var ctx = new SqliteTestContext();
        SeedHidden(ctx);

        Assert.Equal("Emil Eapwald ist mir nicht bekannt.",
            await OldAnswerAsync(ctx, "Emil Eapwald ist mir nicht bekannt.", new NooseiSources([], [], true).ToJson()));
    }

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    /// <summary>A record titled like a label would close every dossier answer there is.</summary>
    [Fact]
    public void Every_label_of_the_dossier_is_kept_out_of_the_name_search()
    {
        var source = string.Concat(Directory.GetFiles(Path.Combine(SourceRoot(), "Services", "Llm"), "DossierContextBuilder*.cs")
            .Select(File.ReadAllText));
        var labels = Regex.Matches(source, "Line\\(sb, \"([^\"]+)\"").Concat(Regex.Matches(source, "\"— ([^\"({]+?) [(—]"))
            .Select(m => m.Groups[1].Value).Where(l => l.Length >= 4).Distinct().ToList();

        Assert.True(labels.Count > 100);
        Assert.DoesNotContain(labels, l => !HiddenNames.LabelWords.Contains(l));
    }

    // ---- notifications read by FIBI ----

    [Theory]
    [InlineData("/personen/p1?tab=doks", "Person", "p1")]
    [InlineData("/fraktionen/f1", "Faction", "f1")]
    [InlineData("/lageberichte/x", null, null)]
    [InlineData(null, null, null)]
    public void A_notification_is_matched_by_the_record_it_links_to(string? href, string? type, string? id)
        => Assert.Equal(type is null ? null : (type, id!), LinkedRecords.Of(href));

    // ---- threat alarm ----

    [Theory]
    [InlineData(DocumentClassification.None, "adm,board,sc")]
    [InlineData(DocumentClassification.Leadership, "adm,board")]
    [InlineData(DocumentClassification.Sap, "adm,board,listed")]
    public async Task The_spike_alarm_rings_only_who_may_open_the_record(DocumentClassification level, string expected)
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(Seed.Agent("board", Rank.Director), Seed.Agent("sc", Rank.SectionChief),
                Seed.Agent("adm", Rank.Trainee, configure: a => a.IsAdmin = true), Seed.Agent("junior", Rank.Trainee));
            if (level == DocumentClassification.Sap)
            {
                db.Users.Add(Seed.Agent("listed", Rank.SectionChief));
                db.SapGrants.Add(new SapGrant { EntityType = nameof(Faction), EntityId = "f1", AgentId = "listed", GrantedAt = DateTime.UtcNow });
            }
            db.Factions.Add(Seed.Faction("f1", "Vagos", f => f.SecrecyLevel = level));
            db.SaveChanges();
        }
        var config = Substitute.For<IThreatScoreConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns(ThreatScoreConfiguration.Default());
        IReadOnlyCollection<string>? rung = null;
        var notifications = Substitute.For<INotificationService>();
        await notifications.NotifyManyAsync(Arg.Do<IReadOnlyCollection<string>>(r => rung = r), NotificationType.ThreatSpike,
            Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        var service = new ThreatScoreService(ctx.Factory, config, notifications);

        await service.NewCalculateAsync("f1");
        using (var db = ctx.NewContext())
        {
            db.Factions.Single().Classification = Classification.SuspicionCase;
            db.SaveChanges();
        }
        await service.NewCalculateAsync("f1");

        Assert.Equal(expected.Split(','), rung!.Order(StringComparer.Ordinal));
    }

    // ---- statistics scope ----

    [Fact]
    public void Switching_restricted_records_off_never_widens_a_scope()
    {
        var partner = TestScopes.Partner(PartnerAgency.LSPD);

        Assert.Equal(partner, StatisticsScope.For(partner, StatisticsRange.Months12, includeRestricted: false).Viewer);
        Assert.Equal(default, StatisticsScope.For(default, StatisticsRange.Months12, includeRestricted: false).Viewer);
        Assert.Equal(ClearanceScope.Everyone,
            StatisticsScope.For(TestScopes.Leader, StatisticsRange.Months12, includeRestricted: false).Clearance);
    }

    [Fact]
    public async Task Agents_of_one_clearance_share_a_chart_and_a_sap_list_member_does_not()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(Seed.Agent("x"), Seed.Agent("y"), Seed.Agent("listed"));
            db.People.Add(Seed.Person("p-sap", "Sven Sapling", p => p.SecrecyLevel = DocumentClassification.Sap));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "p-sap", AgentId = "listed", GrantedAt = DateTime.UtcNow });
            db.SaveChanges();
        }
        using var cache = new MemoryCache(new MemoryCacheOptions());
        async Task<StatisticsScope> Shared(string id)
            => await new StatisticsScope(TestScopes.Field(id), StatisticsRange.Months12).SharedAsync(ctx.Factory, cache);

        var x = await Shared("x");
        Assert.Equal(x.CacheToken, (await Shared("y")).CacheToken);
        Assert.DoesNotContain("x", x.CacheToken.Split(':')[1]);
        var listed = await Shared("listed");
        Assert.NotEqual(x.CacheToken, listed.CacheToken);
        Assert.Equal("listed", listed.Clearance.MeId);
    }

    // ---- FIBI wording ----

    [Fact]
    public async Task Fap_is_no_restricted_record_in_fibi_s_words()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p-fap", "Frida Fahndung", p => p.SecrecyLevel = DocumentClassification.Fap));
            db.People.Add(Seed.Person("p-eap", "Emil Eapwald", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.SaveChanges();
        }
        var tool = ClearanceLeakTests.Filter(ctx);
        var context = NooseiToolContext.From(Board());

        var all = (await tool.InvokeAsync(Args("""{"typ":"Person"}"""), context)).Text.Split('\n');
        Assert.Contains("| FAP", all.Single(l => l.Contains("Frida Fahndung")));
        Assert.DoesNotContain("eingestuft", all.Single(l => l.Contains("Frida Fahndung")));
        Assert.Contains("| eingestuft", all.Single(l => l.Contains("Emil Eapwald")));
        var flagged = (await tool.InvokeAsync(Args("""{"typ":"Person","nur_verschlusssache":true}"""), context)).Text;
        Assert.DoesNotContain("Frida Fahndung", flagged);

        await using var read = ctx.NewContext();
        var fap = (await DossierContextBuilder.BuildAsync(read, nameof(Person), "p-fap", context.Scope))!.Value.Text;
        Assert.Contains("Freigabestufe: FAP (nur FIB-intern, nicht eingestuft)", fap);
        var eap = (await DossierContextBuilder.BuildAsync(read, nameof(Person), "p-eap", context.Scope))!.Value.Text;
        Assert.Contains("Freigabestufe: EAP (eingestuft)", eap);
    }

    // ---- expiring grants ----

    /// <summary>The rail reports before it swaps a section in, so its panel loads with a scope of that moment.</summary>
    [Fact]
    public void Opening_a_section_of_the_statistics_renews_the_scope()
    {
        Assert.Contains("<RecordSectionRail Opening=\"Rebuild\">",
            File.ReadAllText(Path.Combine(SourceRoot(), "Components/Pages/Statistics/Statistics.razor")));
        var rail = File.ReadAllText(Path.Combine(SourceRoot(), "Components/Common/Shared/RecordSectionRail.razor"));
        Assert.Equal(2, Regex.Matches(rail, @"await Opening\.InvokeAsync\(\);\s+SetActive\(").Count);
    }

    /// <summary>A grant ends while the page is open, so the scope is built per load and never kept.</summary>
    [Theory]
    [InlineData("Components/Pages/Statistics/Statistics.razor")]
    [InlineData("Components/Common/Shared/MentionInput.razor")]
    public void The_page_keeps_no_viewer_scope(string file)
    {
        var source = File.ReadAllText(Path.Combine(SourceRoot(), file));

        Assert.DoesNotMatch(@"private ViewerScope\??\s+_", source);
        Assert.Contains("ViewerScope.From(_user)", source);
    }
}
