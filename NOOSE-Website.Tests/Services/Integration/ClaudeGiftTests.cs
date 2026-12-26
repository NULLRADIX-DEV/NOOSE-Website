using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Claude answers for free while one shared monthly counter is below the actor's limit.</summary>
public sealed class ClaudeGiftTests
{
    private const string AgentId = "agent-gift";

    private static ClaimsPrincipal Agent(Rank rank = Rank.SpecialAgent)
        => ClaimsPrincipalBuilder.Agent(AgentId).WithRank(rank).WithCodename("Falke").Build();

    private static ClaimsPrincipal Owner()
        => ClaimsPrincipalBuilder.Agent(AgentId).WithRank(Rank.Director).WithCodename("Falke").AsAiOwner().Build();

    private static LlmOptions Tuning(bool claude = true) => new()
    {
        Enabled = true,
        ApiKey = "k",
        Model = "vendor/model",
        TurnTimeoutSeconds = 30,
        Claude = { ApiKey = claude ? "c" : string.Empty },
    };

    private static async Task SeedAsync(SqliteTestContext ctx, Rank rank = Rank.SpecialAgent, long? over = null)
    {
        await using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent(AgentId, rank, configure: a =>
        {
            a.Rank = rank;
            a.LlmQuotaOverride = over;
            a.Codename = "Falke";
        }));
        await db.SaveChangesAsync();
    }

    private static async Task SpendAsync(SqliteTestContext ctx, decimal usd, string provider = "Claude", DateTime? at = null,
        LlmFeature feature = LlmFeature.Chat)
    {
        var (year, week) = IsoWeekPeriod.Current();
        await using var db = ctx.NewContext();
        db.LlmRequests.Add(new LlmRequestLog
        {
            AgentId = AgentId,
            BudgetYear = year,
            BudgetWeek = week,
            CreatedAt = at ?? DateTime.UtcNow,
            Provider = provider,
            Feature = feature,
            CostUsd = usd,
            Success = true,
        });
        await db.SaveChangesAsync();
    }

    private static ClaudeGiftService Gift(SqliteTestContext ctx, bool claude = true)
        => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()), Options.Create(Tuning(claude)));

    [Fact]
    public async Task Gift_IsOpenForEveryone_BelowTheGeneralLimit()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await SpendAsync(ctx, 19.99m);

        Assert.True(await Gift(ctx).IsGiftedAsync(Agent()));
    }

    [Fact]
    public async Task Gift_BetweenTheLimits_IsLeftToTheBoard()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await SpendAsync(ctx, 20m);
        await SpendAsync(ctx, 5m);

        var gift = Gift(ctx);
        Assert.False(await gift.IsGiftedAsync(Agent()));
        Assert.True(await gift.IsGiftedAsync(Agent(Rank.AssistantDirector)));
    }

    [Fact]
    public async Task Gift_AboveTheBoardLimit_EndsForEveryone()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await SpendAsync(ctx, 33m);

        Assert.False(await Gift(ctx).IsGiftedAsync(Agent(Rank.Director)));
    }

    [Fact]
    public async Task Gift_CountsOnlyClaudeSpend_OfTheRunningMonth()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await SpendAsync(ctx, 50m, provider: "DeepSeek");
        await SpendAsync(ctx, 50m, at: ClaudeGiftService.MonthStartUtc(DateTime.Now).AddSeconds(-1));

        var state = await Gift(ctx).GetStateAsync();

        Assert.Equal(0m, state.SpentUsd);
        Assert.True(state.OpenForAll);
    }

    [Fact]
    public async Task ScanSpend_DoesNotEatTheGift()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        await SpendAsync(ctx, 19m);
        await SpendAsync(ctx, 9m, feature: LlmFeature.InventoryScan);

        var gift = Gift(ctx);

        Assert.True(await gift.IsGiftedAsync(Agent()));
        Assert.Equal(19m, (await gift.GetStateAsync()).SpentUsd);
    }

    [Fact]
    public async Task Gift_ReadOnlySession_IsNeverGifted()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        var demo = ClaimsPrincipalBuilder.Agent(AgentId).WithRank(Rank.Director).WithCodename("Falke").AsDemo().Build();
        Assert.False(await Gift(ctx).IsGiftedAsync(demo));
    }

    [Fact]
    public async Task Gift_WithoutAKey_IsNeverOpen()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        Assert.False(await Gift(ctx, claude: false).IsGiftedAsync(Agent(Rank.Director)));
    }

    [Fact]
    public async Task Gift_SwitchedOff_IsNeverOpen()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var gift = Gift(ctx);
        await gift.SaveAsync(new ClaudeGiftSettings { Enabled = false }, Owner());

        Assert.False(await gift.IsGiftedAsync(Agent(Rank.Director)));
    }

    [Fact]
    public async Task Save_IsTheAiOwnersAlone()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Gift(ctx).SaveAsync(new ClaudeGiftSettings(), Agent(Rank.Director)));
    }

    [Fact]
    public async Task Save_RefusesABoardLimitBelowTheGeneralOne()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Gift(ctx).SaveAsync(
            new ClaudeGiftSettings { MonthlyUsd = 30m, BoardMonthlyUsd = 20m },
            Owner()));
    }

    [Fact]
    public async Task Save_AuditsTheChange_ButNeverTheAmounts()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var gift = Gift(ctx);

        await gift.SaveAsync(new ClaudeGiftSettings { MonthlyUsd = 10m, BoardMonthlyUsd = 15m }, Owner());
        await gift.SaveAsync(new ClaudeGiftSettings { MonthlyUsd = 12m, BoardMonthlyUsd = 17m }, Owner());

        Assert.Equal(12m, (await gift.GetEditableAsync()).MonthlyUsd);
        await using var db = ctx.NewContext();
        var rows = await db.AuditLogs.ToListAsync();
        Assert.Equal(2, rows.Count(a => a.EntityType == ClaudeGiftService.AuditType));
        Assert.DoesNotContain(rows, a => a.ChangesJson is { } c && (c.Contains("Monthly") || c.Contains("17")));
    }

    private static LlmResult Result(string provider, decimal cost = 0.5m, string? content = null, params LlmToolCall[] calls)
        => new("Antwort", calls, new LlmUsage(100, 20, 120, 0, 0, cost), provider,
            provider == "Claude" ? "claude-opus-5-6" : "vendor/model", calls.Length > 0 ? "tool_calls" : "stop",
            "gen-1", 1, 42, content);

    private static async Task<(NooseiGateway Gateway, ILlmService Llm)> GatewayAsync(
        SqliteTestContext ctx, Rank rank = Rank.SpecialAgent, long? over = null, int claudeTurnSeconds = 420)
    {
        await SeedAsync(ctx, rank, over);
        var options = Tuning();
        options.Claude.TurnTimeoutSeconds = claudeTurnSeconds;
        var tuning = Options.Create(options);
        var config = Substitute.For<ILlmQuotaConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns(LlmQuotaConfig.Default());
        var providers = NooseiProviderStub.Returning();
        var quota = new LlmQuotaService(ctx.Factory, config, providers, tuning, NullLogger<LlmQuotaService>.Instance);
        var llm = Substitute.For<ILlmService>();
        llm.IsConfigured.Returns(true);
        var gift = new ClaudeGiftService(ctx.Factory, new MemoryCache(new MemoryCacheOptions()), tuning);
        return (new NooseiGateway(llm, quota, providers, tuning, NullLogger<NooseiGateway>.Instance, gift: gift), llm);
    }

    private static NooseiCall Call(IReadOnlyList<LlmToolDefinition>? tools = null, NooseiToolExecutor? executor = null)
        => new(LlmFeature.Chat, [LlmMessage.System("sys"), LlmMessage.User("Wer führt die Ballas?")],
            LoggedPrompt: "Wer führt die Ballas?", Tools: tools, ToolExecutor: executor);

    [Fact]
    public async Task Gateway_GiftedTurn_RunsOnClaude_AndCostsNoQuota()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx);
        llm.CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Result("Claude", cost: 0.75m));

        var answer = await gateway.AskAsync(Call(), Agent());

        Assert.True(answer.Gifted);
        Assert.Equal(0L, answer.Charge.QuotaTokens);
        await llm.Received(1).CompleteAsync(
            Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.Claude), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        await using var db = ctx.NewContext();
        var row = Assert.Single(await db.LlmRequests.ToListAsync());
        Assert.Equal("Claude", row.Provider);
        Assert.Equal(0.75m, row.CostUsd);
        Assert.Equal(0L, row.QuotaTokens);
    }

    [Fact]
    public async Task Gateway_GiftedTurn_StillNeedsQuota()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx, over: 0);

        await Assert.ThrowsAsync<LlmQuotaExceededException>(() => gateway.AskAsync(Call(), Agent()));
        await llm.DidNotReceive().CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gateway_AfterTheLimit_ChargesTheUsualUpstream()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx);
        await SpendAsync(ctx, 21m);
        llm.CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Result("Baidu", cost: 0.0123m));

        var answer = await gateway.AskAsync(Call(), Agent());

        Assert.False(answer.Gifted);
        Assert.Equal(1_230L, answer.Charge.QuotaTokens);
        await llm.Received(1).CompleteAsync(
            Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.OpenRouter), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gateway_ClaudeDownOnTheFirstRound_FallsBackAndCharges()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx);
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.Claude),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("FIBI ist derzeit nicht erreichbar."));
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.OpenRouter),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Result("Baidu", cost: 0.0123m));

        var answer = await gateway.AskAsync(Call(), Agent());

        Assert.False(answer.Gifted);
        Assert.Equal("Antwort", answer.Text);
        Assert.Equal(1_230L, answer.Charge.QuotaTokens);
    }

    [Fact]
    public async Task Gateway_ClaudeRefusesTheTools_FallsBackInsteadOfDegrading()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx);
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.Claude),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new LlmCapabilityException(false, true));
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.OpenRouter),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(Result("Baidu", cost: 0.0123m));
        var tool = new LlmToolDefinition("suche_akten", "Sucht Akten.",
            System.Text.Json.JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone());

        var answer = await gateway.AskAsync(
            Call([tool], (_, _) => Task.FromResult(NooseiToolOutcome.Plain("Treffer"))), Agent());

        Assert.False(answer.Gifted);
        Assert.False(answer.Degraded);
        await llm.Received(1).CompleteAsync(
            Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.OpenRouter && r.Tools != null),
            Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gateway_ClaudeHangsPastTheTurnClock_FallsBackOnAFreshClock()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx, claudeTurnSeconds: 5);
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.Claude),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(async c =>
            {
                await Task.Delay(Timeout.Infinite, c.ArgAt<CancellationToken>(2));
                return Result("Claude");
            });
        llm.CompleteAsync(Arg.Is<LlmRequest>(r => r.Context.Provider == LlmProvider.OpenRouter),
                Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(c =>
            {
                Assert.False(c.ArgAt<CancellationToken>(2).IsCancellationRequested);
                return Result("Baidu", cost: 0.0123m);
            });

        var answer = await gateway.AskAsync(Call(), Agent());

        Assert.False(answer.Gifted);
        Assert.Equal("Antwort", answer.Text);
    }

    [Fact]
    public async Task Gateway_KeepsClaudesOwnBlocks_ForTheNextRound()
    {
        using var ctx = new SqliteTestContext();
        var (gateway, llm) = await GatewayAsync(ctx);
        var tool = new LlmToolDefinition("suche_akten", "Sucht Akten.",
            System.Text.Json.JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone());
        const string blocks = """[{"type":"thinking","thinking":"","signature":"s"},{"type":"tool_use","id":"t1","name":"suche_akten","input":{}}]""";
        llm.CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(
                Result("Claude", content: blocks, calls: new LlmToolCall("t1", "suche_akten", "{}")),
                Result("Claude"));

        var answer = await gateway.AskAsync(
            Call([tool], (_, _) => Task.FromResult(NooseiToolOutcome.Plain("Treffer"))), Agent());

        var replayed = Assert.Single(answer.Transcript, m => m.Role == LlmRole.Assistant);
        Assert.Equal(blocks, replayed.ProviderContent);
    }

}
