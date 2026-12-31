using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The categories a new database starts with, and what the old build finds after the step.</summary>
public sealed class Phase165MigrationTests
{
    [Fact]
    public async Task Up_brings_the_three_categories_in_their_order()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            foreach (var step in new Phase165_RoutenKategorien().UpOperations.OfType<SqlOperation>())
            {
                await db.Database.ExecuteSqlRawAsync(step.Sql);
            }
        }

        await using var read = ctx.NewContext();
        Assert.Equal(new[] { "Drogen", "Schwarzgeld", "Waffen" },
            await read.DrugRouteCategories.OrderBy(c => c.Sorting).Select(c => c.Name).ToListAsync());
    }

    [Fact]
    public void New_columns_may_stay_empty_so_the_old_build_still_writes()
        => Assert.All(new Phase165_RoutenKategorien().UpOperations.OfType<AddColumnOperation>(), c => Assert.True(c.IsNullable));

    [Fact]
    public void Down_takes_back_everything()
    {
        var down = new Phase165_RoutenKategorien().DownOperations;

        Assert.Equal(new[] { "KategorieId", "VorgangGeschlossenAm", "VorgangStatusVorher" },
            down.OfType<DropColumnOperation>().Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal("RoutenKategorien", Assert.Single(down.OfType<DropTableOperation>()).Name);
    }
}
