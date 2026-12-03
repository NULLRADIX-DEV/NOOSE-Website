using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Financing;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Holds the migrations against the model and the code defaults they must agree with.</summary>
/// <remarks>
/// Every other test runs on SQLite with <c>EnsureCreated</c>, so nothing else notices a model change that has no
/// migration - and at startup EF Core 9 throws on exactly that, which keeps the site down. Like
/// <see cref="MySqlTranslationTests"/> this builds the production provider without a connection.
/// </remarks>
public sealed class MigrationModelTests : IDisposable
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseMySql("server=localhost;database=none", new MariaDbServerVersion(new Version(10, 11)))
        .Options);

    public void Dispose() => _db.Dispose();

    [Fact]
    public void TheModelHasNoChangesWithoutAMigration()
        => Assert.False(
            _db.Database.HasPendingModelChanges(),
            "Das Modell weicht vom Snapshot ab: 'dotnet ef migrations add PhaseNN_<Name>' aus scripts/ erzeugen "
            + "(oder die Entitaetsaenderung zuruecknehmen), sonst startet die App in Produktion nicht.");

    [Fact]
    public void TheRankRemapCoversEveryColumnThatStoresARank()
    {
        var stored = new HashSet<(string Table, string Column)>();
        foreach (var entityType in _db.Model.GetEntityTypes())
        {
            var table = entityType.GetTableName();
            if (table is null)
            {
                continue;
            }

            var store = Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(table, entityType.GetSchema());
            foreach (var property in entityType.GetProperties().Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(Rank)))
            {
                stored.Add((table, property.GetColumnName(store)!));
            }
        }

        var listed = RankCutover.RankColumns.SelectMany(t => t.Columns.Select(c => (t.Table, Column: c))).ToHashSet();

        Assert.Equal(16, listed.Count);
        Assert.Equal(listed, stored);
    }

    [Fact]
    public void TheEarlierCutoverColumnsAreStillAmongTheOnesTheRemapMoves()
    {
        var earlier = FibCutover.RankColumns.SelectMany(t => t.Columns.Select(c => (t.Table, Column: c))).ToHashSet();
        var listed = RankCutover.RankColumns.SelectMany(t => t.Columns.Select(c => (t.Table, Column: c))).ToHashSet();

        Assert.Equal(11, earlier.Count);
        Assert.Subset(listed, earlier);
    }

    [Fact]
    public void TheFinancingStartersAreTheNumbersOfTheCodeDefault()
    {
        var defaults = FinancingBudgetConfig.Default();

        Assert.Equal([4, 6], RankCutover.FinancingStarters.Select(s => s.Rank).ToArray());
        foreach (var (rank, baseMonthly, carryOver) in RankCutover.FinancingStarters)
        {
            var budget = defaults.For((Rank)rank);
            Assert.Equal(baseMonthly, budget.BaseMonthly);
            Assert.Equal(carryOver, budget.CarryOverPercent);
        }
    }

    [Fact]
    public void TheQuotaStartersAreTheNumbersOfTheCodeDefault()
    {
        var defaults = LlmQuotaConfig.Default();

        Assert.Equal([4, 6], RankCutover.QuotaStarters.Select(s => s.Rank).ToArray());
        foreach (var (rank, baseWeekly, carryOver, daily) in RankCutover.QuotaStarters)
        {
            var quota = defaults.For((Rank)rank);
            Assert.Equal(baseWeekly, quota.BaseWeekly);
            Assert.Equal(carryOver, quota.CarryOverPercent);
            Assert.Equal(daily, quota.DailyPercent);
        }
    }

    [Fact]
    public void TheNewRanksSitWhereTheRemapPutsThem()
    {
        Assert.Equal(1, (int)Rank.Trainee);
        Assert.Equal(2, (int)Rank.SpecialAgent);
        Assert.Equal(3, (int)Rank.SeniorSpecialAgent);
        Assert.Equal(4, (int)Rank.AssistantSpecialAgentInCharge);
        Assert.Equal(5, (int)Rank.SpecialAgentInCharge);
        Assert.Equal(6, (int)Rank.DeputySectionChief);
        Assert.Equal(7, (int)Rank.SectionChief);
        Assert.Equal(8, (int)Rank.AssistantDirector);
        Assert.Equal(9, (int)Rank.DeputyDirector);
        Assert.Equal(10, (int)Rank.Director);
    }

    [Fact]
    public void TheMapSendsEveryOldRankToItsNewNumber()
    {
        // old numbers
        (int Old, Rank Rank)[] before =
        [
            (4, Rank.SpecialAgentInCharge),
            (5, Rank.SectionChief),
            (6, Rank.AssistantDirector),
            (7, Rank.DeputyDirector),
            (8, Rank.Director),
        ];

        Assert.Equal(before.Select(b => b.Old).ToArray(), RankCutover.Map.Select(m => m.Old).ToArray());
        Assert.Equal(before.Select(b => (int)b.Rank).ToArray(), RankCutover.Map.Select(m => m.New).ToArray());
    }

    [Fact]
    public void TheMapAndTheStartersLeaveNoNumberUnclaimed()
    {
        // all numbers claimed
        var claimed = new[] { 1, 2, 3 }
            .Concat(RankCutover.Map.Select(m => m.New))
            .Concat(RankCutover.FinancingStarters.Select(s => s.Rank))
            .Order();

        Assert.Equal(Enumerable.Range(1, 10), claimed);
        Assert.Equal(RankCutover.FinancingStarters.Select(s => s.Rank), RankCutover.QuotaStarters.Select(s => s.Rank));
    }
}
