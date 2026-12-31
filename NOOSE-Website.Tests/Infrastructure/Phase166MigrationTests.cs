using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Marks and clocks are added without touching a row, so the old build still writes.</summary>
public sealed class Phase166MigrationTests
{
    [Fact]
    public void Up_only_adds_columns_that_may_stay_empty()
    {
        var up = new Phase166_FotoMarkierungen().UpOperations;

        Assert.Equal(6, up.Count);
        Assert.All(up, o => Assert.True(Assert.IsType<AddColumnOperation>(o).IsNullable));
    }

    [Fact]
    public void Down_takes_back_what_up_added()
    {
        var step = new Phase166_FotoMarkierungen();

        Assert.Equal(step.UpOperations.Cast<AddColumnOperation>().Select(c => $"{c.Table}.{c.Name}").Order(StringComparer.Ordinal),
            step.DownOperations.Cast<DropColumnOperation>().Select(c => $"{c.Table}.{c.Name}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_columns_are_the_ones_the_model_reads()
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        var columns = db.Model.GetEntityTypes()
            .SelectMany(t => t.GetProperties().Select(p => $"{t.GetTableName()}.{p.GetColumnName()}")).ToHashSet(StringComparer.Ordinal);

        Assert.All(new Phase166_FotoMarkierungen().UpOperations.Cast<AddColumnOperation>(), c => Assert.Contains($"{c.Table}.{c.Name}", columns));
    }
}
