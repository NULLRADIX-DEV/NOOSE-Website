using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Checks the relabelling of lowered ranks without MariaDB.</summary>
public sealed class Phase152MigrationTests
{
    [Fact]
    public void UpRelabelsAndDownRestores()
    {
        var up = Assert.IsType<SqlOperation>(Assert.Single(new Phase152_Degradierungen().UpOperations));
        var down = Assert.IsType<SqlOperation>(Assert.Single(new Phase152_Degradierungen().DownOperations));

        Assert.Equal(Phase152_Degradierungen.Relabel, up.Sql);
        Assert.Equal(Phase152_Degradierungen.Restore, down.Sql);
    }

    [Fact]
    public void TheLabelsMatchWhatTheServiceWrites()
    {
        Assert.Contains($"SET `Grund` = '{PromotionRules.HistoryLabel(Rank.DeputyDirector, Rank.DeputySectionChief)}'",
            Phase152_Degradierungen.Relabel, StringComparison.Ordinal);
        Assert.Contains($"WHERE `Grund` = '{PromotionRules.HistoryLabel(Rank.SpecialAgent, Rank.SeniorSpecialAgent)}'",
            Phase152_Degradierungen.Relabel, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyRowsWithALowerNewRankChange()
    {
        Assert.EndsWith("AND `Alt` IS NOT NULL AND `Neu` < `Alt`", Phase152_Degradierungen.Relabel, StringComparison.Ordinal);
        Assert.EndsWith("AND `Alt` IS NOT NULL AND `Neu` < `Alt`", Phase152_Degradierungen.Restore, StringComparison.Ordinal);
    }
}
