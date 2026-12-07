using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Checks the cleanup of leadership departments without MariaDB.</summary>
public sealed class Phase143MigrationTests
{
    [Fact]
    public void TheBackupRunsFirstOutsideTheTransactionThenTheClear()
    {
        var operations = new Phase143_DepartmentFuehrung().UpOperations.Select(o => Assert.IsType<SqlOperation>(o)).ToList();

        Assert.Equal(2, operations.Count);
        Assert.Equal(Phase143_DepartmentFuehrung.Backup, operations[0].Sql);
        Assert.True(operations[0].SuppressTransaction);
        Assert.Equal(Phase143_DepartmentFuehrung.Clear, operations[1].Sql);
        Assert.False(operations[1].SuppressTransaction);
    }

    [Fact]
    public void TheWhereTakesTheLeadershipWithADepartment()
    {
        Assert.Equal($"`Dienstgrad` >= {(int)Rank.DeputySectionChief} AND `Department` IS NOT NULL",
            Phase143_DepartmentFuehrung.Where);
        Assert.Equal("`Dienstgrad` >= 6 AND `Department` IS NOT NULL", Phase143_DepartmentFuehrung.Where);
    }

    [Fact]
    public void TheBackupCopiesIdAndDepartmentOfTheSameRows()
    {
        var backup = Phase143_DepartmentFuehrung.Backup;

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS `AspNetUsers_DepartmentFuehrung_Sicherung` AS SELECT `Id`, `Department` FROM `AspNetUsers` WHERE ",
            backup, StringComparison.Ordinal);
        Assert.EndsWith(Phase143_DepartmentFuehrung.Where, backup, StringComparison.Ordinal);
    }

    [Fact]
    public void TheClearEmptiesTheDepartmentAndRenewsTheStamp()
    {
        var clear = Phase143_DepartmentFuehrung.Clear;

        Assert.StartsWith("UPDATE `AspNetUsers` SET `Department` = NULL, ", clear, StringComparison.Ordinal);
        // claim follows
        Assert.Contains("`SecurityStamp` = UPPER(REPLACE(UUID(), '-', ''))", clear, StringComparison.Ordinal);
        Assert.EndsWith($"WHERE {Phase143_DepartmentFuehrung.Where}", clear, StringComparison.Ordinal);
        Assert.DoesNotContain('@', clear);
    }
}
