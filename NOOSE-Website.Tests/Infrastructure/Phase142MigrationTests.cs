using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NOOSE_Website.Data.Migrations;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Checks the restructuring migration without MariaDB.</summary>
public sealed class Phase142MigrationTests
{
    private static IReadOnlyList<string> Data => Phase142_Umstrukturierung.DataStatements;

    private static IReadOnlyList<string> Outside =>
        Phase142_Umstrukturierung.BackupStatements.Append(Phase142_Umstrukturierung.AddDepartmentColumn).ToList();

    [Fact]
    public void TheBackupsAndTheColumnRunFirstOutsideTheTransaction()
    {
        var operations = new Phase142_Umstrukturierung().UpOperations.Select(o => Assert.IsType<SqlOperation>(o)).ToList();

        Assert.Equal(Outside, operations.Take(Outside.Count).Select(o => o.Sql).ToList());
        Assert.All(operations.Take(Outside.Count), o => Assert.True(o.SuppressTransaction));
        Assert.All(Phase142_Umstrukturierung.BackupStatements, s =>
        {
            Assert.StartsWith("CREATE TABLE IF NOT EXISTS `", s, StringComparison.Ordinal);
            Assert.Contains("_Umbau_Sicherung` AS SELECT ", s, StringComparison.Ordinal);
        });
        Assert.Contains("ADD COLUMN IF NOT EXISTS `Department` int NULL", Phase142_Umstrukturierung.AddDepartmentColumn, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDataStepsAreOneTransactionOfPlainUpdates()
    {
        var operations = new Phase142_Umstrukturierung().UpOperations.Select(o => Assert.IsType<SqlOperation>(o)).Skip(Outside.Count).ToList();

        Assert.Equal(Data, operations.Select(o => o.Sql).ToList());
        Assert.All(operations, o =>
        {
            Assert.False(o.SuppressTransaction);
            // DDL commits early
            Assert.StartsWith("UPDATE ", o.Sql, StringComparison.Ordinal);
            Assert.DoesNotContain("CREATE ", o.Sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ALTER ", o.Sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DROP ", o.Sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain('@', o.Sql);
        });
    }

    [Fact]
    public void EveryRankColumnMapsExactlyThroughTheMap()
    {
        var expected = RankCutover.Map.Select(m => (m.Old, m.New)).ToList();
        var moved = string.Join(", ", RankCutover.Map.Select(m => m.Old));

        Assert.Equal(RankCutover.RankColumns.Count, Phase142_Umstrukturierung.RankStatements.Count);
        foreach (var ((table, columns), sql) in RankCutover.RankColumns.Zip(Phase142_Umstrukturierung.RankStatements))
        {
            Assert.StartsWith($"UPDATE `{table}` SET ", sql, StringComparison.Ordinal);
            Assert.Contains(sql, Data);
            foreach (var column in columns)
            {
                var match = Regex.Match(sql, $"`{column}` = CASE `{column}` (?<arms>(WHEN \\d+ THEN \\d+ )+)ELSE `{column}` END");
                Assert.True(match.Success, $"{table}.{column} hat kein CASE.");
                var arms = Regex.Matches(match.Groups["arms"].Value, @"WHEN (\d+) THEN (\d+)")
                    .Select(m => (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)))
                    .ToList();
                Assert.Equal(expected, arms);
                Assert.Contains($"`{column}` IN ({moved})", sql, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void RankKeysMoveHighestFirstSoNoEntryMovesTwice()
    {
        var moves = Data
            .Select(s => Regex.Match(s, @"^UPDATE `SystemEinstellungen` SET `Wert` = JSON_SET\(JSON_REMOVE\(`Wert`, '(?<table>[^']+)\.""(?<old>\d+)""'\), '\k<table>\.""(?<new>\d+)""'.* `Schluessel` = '(?<setting>\w+)'"))
            .Where(m => m.Success)
            .GroupBy(m => (Setting: m.Groups["setting"].Value, Table: m.Groups["table"].Value))
            .ToList();

        // seven table moves
        Assert.Equal(7, moves.Count);
        foreach (var group in moves)
        {
            var pairs = group.Select(m => (int.Parse(m.Groups["old"].Value), int.Parse(m.Groups["new"].Value))).ToList();
            Assert.Equal(RankCutover.Map.OrderByDescending(m => m.Old).Select(m => (m.Old, m.New)), pairs);
        }
    }

    [Theory]
    [InlineData("FinanzierungsBudgets")]
    [InlineData("KiKontingente")]
    [InlineData("VerpflegungsLimits")]
    public void TheNewRanksGetAStarterAfterTheMoves(string setting)
    {
        var statements = Data.ToList();
        var lastMove = statements.FindLastIndex(s =>
            s.StartsWith("UPDATE `SystemEinstellungen` SET `Wert` = JSON_SET(", StringComparison.Ordinal)
            && s.Contains($"`Schluessel` = '{setting}'", StringComparison.Ordinal));

        Assert.True(lastMove >= 0);
        foreach (var rank in RankCutover.FinancingStarters.Select(s => s.Rank))
        {
            var insert = statements.FindIndex(s =>
                s.Contains($"JSON_INSERT(`Wert`, '$.Ranks.\"{rank}\"'", StringComparison.Ordinal)
                && s.Contains($"`Schluessel` = '{setting}'", StringComparison.Ordinal));
            Assert.True(insert > lastMove, $"{setting}: Rang {rank} bekommt keinen Startwert nach dem Verschieben.");
        }
    }

    [Fact]
    public void TheCtdTablesOfTheDivisionSettingsAreDropped()
    {
        foreach (var setting in new[] { "FinanzierungsBudgets", "VerpflegungsLimits" })
        {
            Assert.Contains(Data, s => s.StartsWith("UPDATE `SystemEinstellungen` SET `Wert` = JSON_REMOVE(`Wert`, '$.Divisions.\"2\"')", StringComparison.Ordinal)
                && s.Contains($"`Schluessel` = '{setting}'", StringComparison.Ordinal));
        }
        Assert.Equal(2, (int)Division.Ctd);
    }

    [Fact]
    public void RuleRanksAreReplacedHighestFirstWithoutChains()
    {
        var sql = Assert.Single(Data, s => s.StartsWith("UPDATE `GegenaufklaerungsRegeln`", StringComparison.Ordinal));
        // innermost REPLACE first
        var pairs = Regex.Matches(sql, @", '(\d+)', '(\d+)'\)")
            .Select(m => (Old: m.Groups[1].Value, New: m.Groups[2].Value))
            .ToList();

        Assert.Equal(RankCutover.Map.OrderByDescending(m => m.Old).Select(m => ($"{m.Old}", $"{m.New}")), pairs.Select(p => (p.Old, p.New)));
        Assert.All(RankCutover.Map, m => Assert.InRange(m.Old, 1, 9));
        for (var i = 0; i < pairs.Count; i++)
        {
            foreach (var later in pairs.Skip(i + 1))
            {
                Assert.DoesNotContain(later.Old, pairs[i].New, StringComparison.Ordinal);
            }
        }
        // idempotent re-run
        Assert.Contains("JSON_CONTAINS(`DefinitionJson`, '10', '$.ActorRanks')", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheUnitStepsUseTheNumbersOfTheEnums()
    {
        var statements = Data.ToList();
        var ranks = statements.IndexOf(Phase142_Umstrukturierung.RankStatements[0]);
        var department = statements.FindIndex(s => s.StartsWith(
            $"UPDATE `AspNetUsers` SET `Department` = {(int)Department.Ciu} WHERE `Abteilung` = {(int)Division.Ctd} AND `Dienstgrad` >= {(int)Rank.SpecialAgent} ",
            StringComparison.Ordinal));
        var division = statements.IndexOf($"UPDATE `AspNetUsers` SET `Abteilung` = {(int)Division.Id} WHERE `Abteilung` = {(int)Division.Ctd}");
        var tru = statements.FindIndex(s => s.Contains(
            $"`Abteilung` = {(int)Division.Hrt} AND `Dienstgrad` IS NOT NULL AND `Dienstgrad` < {(int)DivisionRules.BoardFloor}", StringComparison.Ordinal));

        Assert.True(ranks >= 0 && ranks < department, "Die Raenge muessen vor den Abteilungen umziehen.");
        Assert.True(department < division, "Das CIU-Department liest die alte CTD-Abteilung.");
        Assert.True(division < tru, "Das TRU-Flag folgt der neuen Abteilung.");
        Assert.Contains(
            $"UPDATE `DvoAbsaetze` SET `Zielgruppe` = {(int)RegulationAudience.Id} WHERE `Zielgruppe` = {(int)RegulationAudience.Ctd}", statements);
        Assert.Contains(
            $"UPDATE `DvoAbsatzFassungen` SET `Zielgruppe` = {(int)RegulationAudience.Id} WHERE `Zielgruppe` = {(int)RegulationAudience.Ctd}", statements);
        Assert.Contains($"UPDATE `Einsatzalarme` SET `Ziel` = {(int)Division.Id} WHERE `Ziel` = {(int)Division.Ctd}", statements);
        Assert.Contains(statements, s => s.StartsWith("UPDATE `Versetzungsantraege` ", StringComparison.Ordinal)
            && s.Contains($"`Status` IN ({(int)TransferRequestStatus.Open}, {(int)TransferRequestStatus.Heard})", StringComparison.Ordinal));
        Assert.Equal("UPDATE `AspNetUsers` SET `SecurityStamp` = UUID() WHERE `Dienstgrad` IS NOT NULL", statements[^1]);
    }

    [Fact]
    public void TheDiscordMappingLosesTheOldDivisionNames()
    {
        // Cid key fails
        Assert.False(Enum.TryParse<Division>("Cid", out _));
        foreach (var map in new[] { "$.ByDivision", "$.ByDivisionRank" })
        {
            Assert.Contains(Data, s => s.Contains($"'{map}.\"{nameof(Division.Id)}\"', JSON_EXTRACT(`Wert`, '{map}.\"Cid\"')", StringComparison.Ordinal)
                && s.Contains("`Schluessel` = 'DiscordRollenZuordnung'", StringComparison.Ordinal));
            Assert.Contains(Data, s => s.StartsWith($"UPDATE `SystemEinstellungen` SET `Wert` = JSON_REMOVE(`Wert`, '{map}.\"Cid\"')", StringComparison.Ordinal));
            Assert.Contains(Data, s => s.StartsWith($"UPDATE `SystemEinstellungen` SET `Wert` = JSON_REMOVE(`Wert`, '{map}.\"{nameof(Division.Ctd)}\"')", StringComparison.Ordinal));
        }
    }
}
