using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Runs the badge number rewrite on SQLite.</summary>
public sealed class Phase153MigrationTests
{
    [Fact]
    public async Task UpTurnsRomanIntoDigitsAndKeepsOtherValues()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("plain", Rank.SpecialAgent, configure: a => a.BadgeNumber = "XL"),
                Seed.Agent("messy", Rank.SpecialAgent, configure: a => a.PendingBadgeNumber = " xiv "),
                Seed.Agent("legacy", Rank.SpecialAgent, configure: a => a.BadgeNumber = "A-12"),
                Seed.Agent("none", Rank.SpecialAgent));
            await db.SaveChangesAsync();
        }

        await Run(ctx, new Phase153_DienstnummernAlsZahlen().UpOperations);

        await using var read = ctx.NewContext();
        var agents = await read.Users.AsNoTracking().ToDictionaryAsync(a => a.Id);
        Assert.Equal("40", agents["plain"].BadgeNumber);
        Assert.Equal("14", agents["messy"].PendingBadgeNumber);
        Assert.Equal("A-12", agents["legacy"].BadgeNumber);
        Assert.Null(agents["none"].BadgeNumber);
    }

    [Fact]
    public async Task EveryNumberSurvivesDownAndUp()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Users.AddRange(BadgeNumbers.All.Select(n =>
                Seed.Agent("a" + n, Rank.SpecialAgent, configure: a => a.BadgeNumber = n)));
            await db.SaveChangesAsync();
        }

        var migration = new Phase153_DienstnummernAlsZahlen();
        await Run(ctx, migration.DownOperations);
        await using (var roman = ctx.NewContext())
        {
            Assert.Equal("XXXVIII", (await roman.Users.AsNoTracking().SingleAsync(a => a.Id == "a38")).BadgeNumber);
        }
        await Run(ctx, migration.UpOperations);

        await using var read = ctx.NewContext();
        Assert.All(await read.Users.AsNoTracking().ToListAsync(), a => Assert.Equal(a.Id, "a" + a.BadgeNumber));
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
