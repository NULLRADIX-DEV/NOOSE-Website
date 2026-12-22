using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Runs the two-digit badge number rewrite on SQLite.</summary>
public sealed class Phase156MigrationTests
{
    [Fact]
    public async Task UpPadsSingleDigitsOnlyAndDownRevertsThem()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("single", Rank.SpecialAgent, configure: a => a.BadgeNumber = "4"),
                Seed.Agent("pending", Rank.SpecialAgent, configure: a => a.PendingBadgeNumber = " 9 "),
                Seed.Agent("double", Rank.SpecialAgent, configure: a => a.BadgeNumber = "40"),
                Seed.Agent("legacy", Rank.SpecialAgent, configure: a => a.BadgeNumber = "A-1"),
                Seed.Agent("none", Rank.SpecialAgent));
            await db.SaveChangesAsync();
        }
        var migration = new Phase156_DienstnummernZweistellig();

        await Run(ctx, migration.UpOperations);
        await using (var padded = ctx.NewContext())
        {
            var agents = await padded.Users.AsNoTracking().ToDictionaryAsync(a => a.Id);
            Assert.Equal("04", agents["single"].BadgeNumber);
            Assert.Equal("09", agents["pending"].PendingBadgeNumber);
            Assert.Equal("40", agents["double"].BadgeNumber);
            Assert.Equal("A-1", agents["legacy"].BadgeNumber);
            Assert.Null(agents["none"].BadgeNumber);
        }

        await Run(ctx, migration.DownOperations);
        await using var read = ctx.NewContext();
        Assert.Equal("4", (await read.Users.AsNoTracking().SingleAsync(a => a.Id == "single")).BadgeNumber);
    }

    private static async Task Run(SqliteTestContext ctx, IReadOnlyList<MigrationOperation> operations)
    {
        await using var db = ctx.NewContext();
        foreach (var operation in operations)
        {
            await db.Database.ExecuteSqlRawAsync(Assert.IsType<SqlOperation>(operation).Sql);
        }
    }
}
