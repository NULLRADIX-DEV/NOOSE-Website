using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Reading screenshots has its own monthly money and a daily count per agent.</summary>
public sealed class InventoryScanBudgetTests
{
    private const string AgentId = "agent-scan";

    private static ClaimsPrincipalBuilder Builder()
        => ClaimsPrincipalBuilder.Agent(AgentId).WithRank(Rank.SpecialAgent).WithCodename("Falke");

    private static ClaimsPrincipal Agent() => Builder().Build();

    private static ClaimsPrincipal Owner() => Builder().AsAiOwner().Build();

    private static IOptions<LlmOptions> Tuning(bool claude = true) => Options.Create(new LlmOptions
    {
        Enabled = true,
        ApiKey = "k",
        Model = "vendor/model",
        Claude = { ApiKey = claude ? "c" : string.Empty },
    });

    private static InventoryScanBudget Budget(SqliteTestContext ctx, bool claude = true) => new(ctx.Factory, Tuning(claude));

    private static async Task SeedRowsAsync(SqliteTestContext ctx, int count = 1, decimal usd = 0m, string agentId = AgentId,
        LlmFeature feature = LlmFeature.InventoryScan, DateTime? at = null, bool success = true,
        LlmFailureKind? failure = null)
    {
        var (year, week) = IsoWeekPeriod.Current();
        await using var db = ctx.NewContext();
        for (var i = 0; i < count; i++)
        {
            db.LlmRequests.Add(new LlmRequestLog
            {
                AgentId = agentId,
                BudgetYear = year,
                BudgetWeek = week,
                CreatedAt = at ?? DateTime.UtcNow,
                Feature = feature,
                Provider = "Claude",
                CostUsd = usd,
                Success = success,
                FailureKind = failure,
            });
        }
        await db.SaveChangesAsync();
    }

    [Theory]
    [InlineData(9.99, true)]
    [InlineData(10.0, false)]
    public async Task Budget_ClosesForEveryone_AtTheMonthlyLimit(double spent, bool open)
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, usd: (decimal)spent, agentId: "someone-else");

        var state = await Budget(ctx).GetStateAsync(Agent());

        Assert.Equal(open, state.Available);
        Assert.Equal(open, state.Reason is null);
    }

    [Fact]
    public async Task Budget_CountsOnlyScans_OfTheRunningMonth()
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, usd: 50m, feature: LlmFeature.Chat);
        await SeedRowsAsync(ctx, usd: 50m, at: ClaudeGiftService.MonthStartUtc(DateTime.Now).AddSeconds(-1));

        Assert.True((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Theory]
    [InlineData(LlmFailureKind.Cancelled, 49, true)]
    [InlineData(LlmFailureKind.Cancelled, 50, false)]
    [InlineData(LlmFailureKind.Timeout, 49, true)]
    [InlineData(LlmFailureKind.Timeout, 50, false)]
    [InlineData(LlmFailureKind.Upstream, 100, true)]
    [InlineData(LlmFailureKind.Unknown, 100, true)]
    [InlineData(null, 100, true)]
    public async Task Budget_CountsAFlatPrice_OnlyForUnansweredReads(LlmFailureKind? failure, int rows, bool open)
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, rows, agentId: "someone-else", success: false, failure: failure);

        Assert.Equal(open, (await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Budget_CancelledReadWithARealCost_CountsOnlyThatCost()
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, 50, usd: 0.19m, agentId: "someone-else", success: false, failure: LlmFailureKind.Cancelled);

        Assert.True((await Budget(ctx).GetStateAsync(Agent())).Available);

        // 9.50 so far
        await SeedRowsAsync(ctx, 3, agentId: "someone-else", success: false, failure: LlmFailureKind.Cancelled);
        Assert.False((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Budget_UnansweredReadsOfLastMonth_DoNotCount()
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, 100, agentId: "someone-else", success: false, failure: LlmFailureKind.Cancelled,
            at: ClaudeGiftService.MonthStartUtc(DateTime.Now).AddSeconds(-1));

        Assert.True((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Theory]
    [InlineData(InventoryScanBudget.DailyScans - 1, true)]
    [InlineData(InventoryScanBudget.DailyScans, false)]
    public async Task Budget_ClosesForTheAgent_AtTheDailyCount(int scans, bool open)
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, scans);

        var state = await Budget(ctx).GetStateAsync(Agent());

        Assert.Equal(open, state.Available);
        if (!open)
        {
            Assert.Equal("Du hast heute schon 60-mal auslesen lassen. Morgen geht es weiter, "
                + "bis dahin trag die Gegenstände bitte von Hand ein.", state.Reason);
        }
    }

    [Fact]
    public async Task Budget_DailyCount_IgnoresOtherAgentsOtherFeaturesAndYesterday()
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, InventoryScanBudget.DailyScans, agentId: "someone-else");
        await SeedRowsAsync(ctx, InventoryScanBudget.DailyScans, feature: LlmFeature.Chat);
        await SeedRowsAsync(ctx, InventoryScanBudget.DailyScans, at: InventoryScanBudget.DayStartUtc(DateTime.Now).AddSeconds(-1));

        Assert.True((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Budget_DailyCount_IncludesFailedReads()
    {
        using var ctx = new SqliteTestContext();
        await SeedRowsAsync(ctx, InventoryScanBudget.DailyScans, success: false);

        Assert.False((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Budget_WithoutAClaudeKey_IsClosed()
    {
        using var ctx = new SqliteTestContext();

        var state = await Budget(ctx, claude: false).GetStateAsync(Agent());

        Assert.False(state.Available);
        Assert.NotNull(state.Reason);
    }

    [Theory]
    [InlineData("partner")]
    [InlineData("supervision")]
    [InlineData("demo")]
    public async Task Budget_IsClosed_ForRolesThatMayNotWrite(string role)
    {
        using var ctx = new SqliteTestContext();
        ClaimsPrincipal actor = role switch
        {
            "partner" => Builder().AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(),
            "supervision" => Builder().AsTeamLead().Build(),
            _ => Builder().AsDemo().Build(),
        };

        Assert.False((await Budget(ctx).GetStateAsync(actor)).Available);
    }

    [Fact]
    public async Task Budget_WithAnUnreadableCounter_IsClosed()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"KiAnfragen\"");
        }

        Assert.False((await Budget(ctx).GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Budget_SwitchedOff_IsClosed()
    {
        using var ctx = new SqliteTestContext();
        var budget = Budget(ctx);
        await budget.SaveAsync(new InventoryScanSettings { Enabled = false }, Owner());

        Assert.False((await budget.GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Ensure_ThrowsTheReason()
    {
        using var ctx = new SqliteTestContext();
        var budget = Budget(ctx);
        await budget.EnsureAsync(Agent());
        await SeedRowsAsync(ctx, usd: 10m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => budget.EnsureAsync(Agent()));

        Assert.Equal((await budget.GetStateAsync(Agent())).Reason, error.Message);
    }

    [Fact]
    public async Task Save_IsTheAiOwnersAlone()
    {
        using var ctx = new SqliteTestContext();
        var director = Builder().WithRank(Rank.Director).Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => Budget(ctx).SaveAsync(new InventoryScanSettings(), director));
    }

    [Theory]
    [InlineData(-0.01, false)]
    [InlineData(0.0, true)]
    [InlineData(500.0, true)]
    [InlineData(500.01, false)]
    public async Task Save_TakesZeroToFiveHundred(double usd, bool accepted)
    {
        using var ctx = new SqliteTestContext();
        var budget = Budget(ctx);
        var settings = new InventoryScanSettings { MonthlyUsd = (decimal)usd };

        if (!accepted)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => budget.SaveAsync(settings, Owner()));
            return;
        }
        await budget.SaveAsync(settings, Owner());

        Assert.Equal((decimal)usd, (await budget.GetEditableAsync()).MonthlyUsd);
        Assert.Equal(usd > 0, (await budget.GetStateAsync(Agent())).Available);
    }

    [Fact]
    public async Task Save_AuditsOnAndOff_ButNeverTheAmount()
    {
        using var ctx = new SqliteTestContext();
        var budget = Budget(ctx);

        await budget.SaveAsync(new InventoryScanSettings { MonthlyUsd = 123m }, Owner());
        await budget.SaveAsync(new InventoryScanSettings { Enabled = false, MonthlyUsd = 321m }, Owner());

        await using var db = ctx.NewContext();
        var rows = await db.AuditLogs.ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, a => Assert.Equal(InventoryScanBudget.AuditType, a.EntityType));
        Assert.Single(rows, a => a.ChangesJson!.Contains("\"an\""));
        Assert.Single(rows, a => a.ChangesJson!.Contains("\"aus\""));
        Assert.DoesNotContain(rows, a => a.ChangesJson!.Contains("123") || a.ChangesJson!.Contains("321"));
    }

    [Fact]
    public async Task Gateway_BookedScan_CostsNoQuota_AndUsesUpTheDay()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            // empty quota on purpose
            db.Users.Add(Seed.Agent(AgentId, Rank.SpecialAgent, configure: a =>
            {
                a.Rank = Rank.SpecialAgent;
                a.LlmQuotaOverride = 0;
                a.Codename = "Falke";
            }));
            await db.SaveChangesAsync();
        }
        await SeedRowsAsync(ctx, InventoryScanBudget.DailyScans - 1);
        var config = Substitute.For<ILlmQuotaConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns(LlmQuotaConfig.Default());
        var providers = NooseiProviderStub.Returning();
        var quota = new LlmQuotaService(ctx.Factory, config, providers, Tuning(), NullLogger<LlmQuotaService>.Instance);
        var llm = Substitute.For<ILlmService>();
        llm.CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>())
            .Returns(new LlmResult("{}", [], new LlmUsage(100, 20, 120, 0, 0, 0.02m), "Claude", "claude-sonnet-5-6", "stop", "gen-1", 1, 42));
        var gateway = new NooseiGateway(llm, quota, providers, Tuning(), NullLogger<NooseiGateway>.Instance, scans: Budget(ctx));
        var call = new NooseiCall(LlmFeature.InventoryScan, [LlmMessage.User("Lies das Inventar.")], LoggedPrompt: "1 Bild", LogAnswer: false);

        var answer = await gateway.AskAsync(call, Agent());
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.AskAsync(call, Agent()));

        Assert.Equal(0L, answer.Charge.QuotaTokens);
        await llm.ReceivedWithAnyArgs(1).CompleteAsync(default!, default!, default);
        await using var check = ctx.NewContext();
        var row = Assert.Single(await check.LlmRequests.Where(r => r.Prompt == "1 Bild").ToListAsync());
        Assert.Equal(0.02m, row.CostUsd);
        Assert.Equal(0L, row.QuotaTokens);
        Assert.Null(row.Answer);
    }
}
