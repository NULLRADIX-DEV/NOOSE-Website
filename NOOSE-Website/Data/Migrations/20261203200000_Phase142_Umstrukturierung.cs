using Microsoft.EntityFrameworkCore.Migrations;
using NOOSE_Website.Infrastructure;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase142_Umstrukturierung : Migration
    {
        private const string Users = "AspNetUsers";
        private const string Financing = "FinanzierungsBudgets";
        private const string Quota = "KiKontingente";
        private const string Food = "VerpflegungsLimits";
        private const string DiscordRoles = "DiscordRollenZuordnung";

        /// <summary>Division keys kept in the per-division tables.</summary>
        private static readonly string[] KeptDivisionKeys = ["1", "3"];

        /// <summary>Copies of the rows the restructuring rewrites.</summary>
        public static IReadOnlyList<string> BackupStatements { get; } = Backups().ToList();

        /// <summary>The department column, added idempotently.</summary>
        public const string AddDepartmentColumn = "ALTER TABLE `AspNetUsers` ADD COLUMN IF NOT EXISTS `Department` int NULL";

        /// <summary>One statement per rank table, each column through one CASE of the map.</summary>
        public static IReadOnlyList<string> RankStatements { get; } = RankCutover.RankColumns
            .Select(t => RankUpdate(t.Table, t.Columns))
            .ToList();

        /// <summary>Every data statement, in order.</summary>
        public static IReadOnlyList<string> DataStatements { get; } = DataSteps().ToList();

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DDL commits implicitly
            foreach (var sql in BackupStatements)
            {
                migrationBuilder.Sql(sql, suppressTransaction: true);
            }
            migrationBuilder.Sql(AddDepartmentColumn, suppressTransaction: true);

            // all or nothing
            foreach (var sql in DataStatements)
            {
                migrationBuilder.Sql(sql);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // restore from dump
        }

        private static IEnumerable<string> Backups()
        {
            yield return $"CREATE TABLE IF NOT EXISTS `{Users}_Umbau_Sicherung` AS " +
                $"SELECT `Id`, `Dienstgrad`, `Abteilung`, `IstTRU` FROM `{Users}` WHERE `Dienstgrad` IS NOT NULL OR `Abteilung` IS NOT NULL";

            foreach (var (table, columns) in RankCutover.RankColumns.Where(t => t.Table != Users))
            {
                yield return $"CREATE TABLE IF NOT EXISTS `{table}_Umbau_Sicherung` AS " +
                    $"SELECT `Id`, {string.Join(", ", columns.Select(c => $"`{c}`"))} FROM `{table}` WHERE {MovedWhere(columns)}";
            }

            yield return "CREATE TABLE IF NOT EXISTS `SystemEinstellungen_Umbau_Sicherung` AS SELECT * FROM `SystemEinstellungen` " +
                $"WHERE `Schluessel` IN ('{Financing}', '{Quota}', '{Food}', '{DiscordRoles}')";
            yield return "CREATE TABLE IF NOT EXISTS `GegenaufklaerungsRegeln_Umbau_Sicherung` AS " +
                "SELECT `Id`, `DefinitionJson` FROM `GegenaufklaerungsRegeln`";
            yield return "CREATE TABLE IF NOT EXISTS `DvoAbsaetze_Umbau_Sicherung` AS " +
                "SELECT `Id`, `Zielgruppe` FROM `DvoAbsaetze` WHERE `Zielgruppe` = 3";
            yield return "CREATE TABLE IF NOT EXISTS `DvoAbsatzFassungen_Umbau_Sicherung` AS " +
                "SELECT `Id`, `Zielgruppe` FROM `DvoAbsatzFassungen` WHERE `Zielgruppe` = 3";
            yield return "CREATE TABLE IF NOT EXISTS `Einsatzalarme_Umbau_Sicherung` AS " +
                "SELECT `Id`, `Ziel` FROM `Einsatzalarme` WHERE `Ziel` = 2";
            yield return "CREATE TABLE IF NOT EXISTS `Versetzungsantraege_Umbau_Sicherung` AS " +
                "SELECT `Id`, `VonAbteilung`, `NachAbteilung`, `Status` FROM `Versetzungsantraege` WHERE `VonAbteilung` = 2 OR `NachAbteilung` = 2";
        }

        private static IEnumerable<string> DataSteps()
        {
            // 1. ranks
            foreach (var sql in RankStatements)
            {
                yield return sql;
            }

            // 2. rank-keyed settings
            foreach (var setting in new[] { Financing, Food })
            {
                yield return RemoveKey(setting, "$.Divisions.\"2\"");
            }
            foreach (var setting in new[] { Financing, Quota, Food })
            {
                foreach (var sql in MoveRanks(setting, "$.Ranks"))
                {
                    yield return sql;
                }
            }
            foreach (var setting in new[] { Financing, Food })
            {
                foreach (var key in KeptDivisionKeys)
                {
                    foreach (var sql in MoveRanks(setting, $"$.Divisions.\"{key}\""))
                    {
                        yield return sql;
                    }
                }
            }
            foreach (var (rank, baseMonthly, carryOver) in RankCutover.FinancingStarters)
            {
                yield return AddKey(Financing, "$.Ranks", $"{rank}",
                    $"JSON_OBJECT('BaseMonthly', {baseMonthly}, 'CarryOverPercent', {carryOver})");
            }
            foreach (var (rank, baseWeekly, carryOver, daily) in RankCutover.QuotaStarters)
            {
                yield return AddKey(Quota, "$.Ranks", $"{rank}",
                    $"JSON_OBJECT('BaseWeekly', {baseWeekly}, 'CarryOverPercent', {carryOver}, 'DailyPercent', {daily})");
            }
            foreach (var (rank, _, _) in RankCutover.FinancingStarters)
            {
                // copies next rank
                yield return AddKey(Food, "$.Ranks", $"{rank}", $"JSON_EXTRACT(`Wert`, '$.Ranks.\"{rank + 1}\"')",
                    $"JSON_EXISTS(`Wert`, '$.Ranks.\"{rank + 1}\"')");
            }

            // 3. counter-intelligence ranks
            yield return ActorRanksUpdate();

            // 4. CTD dissolved
            yield return $"UPDATE `{Users}` SET `Department` = 3 " +
                "WHERE `Abteilung` = 2 AND `Dienstgrad` >= 2 AND `Partnerbehoerde` IS NULL AND `Department` IS NULL";
            yield return $"UPDATE `{Users}` SET `Abteilung` = 1 WHERE `Abteilung` = 2";
            yield return $"UPDATE `{Users}` SET `IstTRU` = IF(`Abteilung` = 3 AND `Dienstgrad` IS NOT NULL AND `Dienstgrad` < 8, 1, 0) " +
                "WHERE `Abteilung` IS NOT NULL";
            yield return "UPDATE `Einsatzalarme` SET `Ziel` = 1 WHERE `Ziel` = 2";
            // open only
            yield return "UPDATE `Versetzungsantraege` SET `VonAbteilung` = IF(`VonAbteilung` = 2, 1, `VonAbteilung`), " +
                "`NachAbteilung` = IF(`NachAbteilung` = 2, 1, `NachAbteilung`) " +
                "WHERE `Status` IN (1, 2) AND (`VonAbteilung` = 2 OR `NachAbteilung` = 2)";
            yield return "UPDATE `DvoAbsaetze` SET `Zielgruppe` = 2 WHERE `Zielgruppe` = 3";
            yield return "UPDATE `DvoAbsatzFassungen` SET `Zielgruppe` = 2 WHERE `Zielgruppe` = 3";

            // 5. Discord keys
            foreach (var map in new[] { "$.ByDivision", "$.ByDivisionRank" })
            {
                yield return MoveKey(DiscordRoles, map, "Cid", "Id");
                yield return RemoveKey(DiscordRoles, $"{map}.\"Cid\"");
                yield return RemoveKey(DiscordRoles, $"{map}.\"Ctd\"");
            }

            // 6. fresh claims
            yield return $"UPDATE `{Users}` SET `SecurityStamp` = UUID() WHERE `Dienstgrad` IS NOT NULL";
        }

        /// <summary>Maps every rank column of a table in one statement.</summary>
        private static string RankUpdate(string table, string[] columns)
        {
            var set = string.Join(", ", columns.Select(c => $"`{c}` = {RankCase($"`{c}`")}"));
            return $"UPDATE `{table}` SET {set} WHERE {MovedWhere(columns)}";
        }

        private static string RankCase(string column) =>
            $"CASE {column} {string.Join(" ", RankCutover.Map.Select(m => $"WHEN {m.Old} THEN {m.New}"))} ELSE {column} END";

        private static string MovedWhere(string[] columns)
        {
            var moved = string.Join(", ", RankCutover.Map.Select(m => m.Old));
            return string.Join(" OR ", columns.Select(c => $"`{c}` IN ({moved})"));
        }

        /// <summary>Moves the highest key first.</summary>
        private static IEnumerable<string> MoveRanks(string setting, string table) =>
            RankCutover.Map.OrderByDescending(m => m.Old).Select(m => MoveKey(setting, table, $"{m.Old}", $"{m.New}"));

        /// <summary>Moves one key of a settings blob.</summary>
        private static string MoveKey(string setting, string table, string oldKey, string newKey) =>
            $"UPDATE `SystemEinstellungen` SET `Wert` = JSON_SET(JSON_REMOVE(`Wert`, '{table}.\"{oldKey}\"'), '{table}.\"{newKey}\"', JSON_EXTRACT(`Wert`, '{table}.\"{oldKey}\"')) " +
            $"WHERE `Schluessel` = '{setting}' AND JSON_VALID(`Wert`) " +
            $"AND JSON_EXISTS(`Wert`, '{table}.\"{oldKey}\"') AND NOT JSON_EXISTS(`Wert`, '{table}.\"{newKey}\"')";

        /// <summary>Adds a missing entry to a settings table.</summary>
        private static string AddKey(string setting, string table, string key, string entry, string condition = null) =>
            $"UPDATE `SystemEinstellungen` SET `Wert` = JSON_INSERT(`Wert`, '{table}.\"{key}\"', {entry}) " +
            $"WHERE `Schluessel` = '{setting}' AND JSON_VALID(`Wert`) " +
            $"AND JSON_EXISTS(`Wert`, '{table}') AND NOT JSON_EXISTS(`Wert`, '{table}.\"{key}\"')" +
            (condition is null ? string.Empty : $" AND {condition}");

        private static string RemoveKey(string setting, string path) =>
            $"UPDATE `SystemEinstellungen` SET `Wert` = JSON_REMOVE(`Wert`, '{path}') " +
            $"WHERE `Schluessel` = '{setting}' AND JSON_VALID(`Wert`) AND JSON_EXISTS(`Wert`, '{path}')";

        /// <summary>Rewrites rule ranks, highest first.</summary>
        private static string ActorRanksUpdate()
        {
            const string ranks = "JSON_EXTRACT(`DefinitionJson`, '$.ActorRanks')";
            var replaced = RankCutover.Map.OrderByDescending(m => m.Old)
                .Aggregate(ranks, (text, m) => $"REPLACE({text}, '{m.Old}', '{m.New}')");
            var anyOld = string.Join(" OR ", RankCutover.Map.Select(m => $"JSON_CONTAINS(`DefinitionJson`, '{m.Old}', '$.ActorRanks')"));
            var anyNew = string.Join(" OR ", RankCutover.Map.Select(m => m.New).Where(n => n > RankCutover.Map.Max(m => m.Old))
                .Select(n => $"JSON_CONTAINS(`DefinitionJson`, '{n}', '$.ActorRanks')"));
            return "UPDATE `GegenaufklaerungsRegeln` SET `DefinitionJson` = " +
                $"JSON_SET(`DefinitionJson`, '$.ActorRanks', JSON_EXTRACT({replaced}, '$')) " +
                "WHERE JSON_VALID(`DefinitionJson`) " +
                "AND JSON_TYPE(JSON_EXTRACT(`DefinitionJson`, '$.ActorRanks')) = 'ARRAY' " +
                $"AND ({anyOld}) AND NOT ({anyNew})";
        }
    }
}
