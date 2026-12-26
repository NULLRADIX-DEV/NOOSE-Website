using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Reading screenshots always logs the same short prompt and is no misuse.</summary>
public sealed class LlmAnomalyServiceTests
{
    private const string AgentId = "agent-serie";

    private static LlmAnomalyService Build(SqliteTestContext ctx)
    {
        var (year, week) = IsoWeekPeriod.Current();
        IReadOnlyList<LlmQuotaStatus> roster =
            [new(AgentId, "Falke", Rank.SpecialAgent, year, week, 50_000, 50_000, 0, 0, 0, 0, false)];
        var config = Substitute.For<ILlmQuotaConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns(LlmQuotaConfig.Default());
        var quota = Substitute.For<ILlmQuotaService>();
        quota.GetRosterStatusAsync(Arg.Any<CancellationToken>()).Returns(roster);
        return new LlmAnomalyService(ctx.Factory, config, quota, TestCache.Empty());
    }

    private static async Task SeedAsync(SqliteTestContext ctx, LlmFeature feature, Func<int, string> prompt)
    {
        var (year, week) = IsoWeekPeriod.Current();
        await using var db = ctx.NewContext();
        for (var i = 0; i < 10; i++)
        {
            db.LlmRequests.Add(new LlmRequestLog
            {
                AgentId = AgentId,
                BudgetYear = year,
                BudgetWeek = week,
                CreatedAt = DateTime.UtcNow,
                Feature = feature,
                Prompt = prompt(i),
                PromptFingerprint = LlmQuotaService.Fingerprint(prompt(i)),
                Success = true,
            });
        }
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ManyScansInARow_RaiseNoFlag()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, LlmFeature.InventoryScan, _ => "2 Bilder");

        Assert.Empty((await Build(ctx).EvaluateAsync()).Flags);
    }

    [Fact]
    public async Task ManyNearIdenticalQuestions_StillRaiseOne()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx, LlmFeature.Chat, i => $"Welche Fahrzeuge fährt die Fraktion Ballas gerade? {i}");

        var flag = Assert.Single((await Build(ctx).EvaluateAsync()).Flags);

        Assert.Equal(AgentId, flag.AgentId);
        Assert.Equal(LlmAnomalyKind.Burst, flag.Kind);
    }
}
