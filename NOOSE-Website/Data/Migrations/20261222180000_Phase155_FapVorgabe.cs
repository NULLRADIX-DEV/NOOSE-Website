using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using NOOSE_Website.Models.Enums;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Moves every open record without a way outside to FAP.</summary>
    public partial class Phase155_FapVorgabe : Migration
    {
        /// <summary>Record tables with their type name in shares and rules.</summary>
        public static readonly IReadOnlyList<(string Table, string Type)> Records =
        [
            ("Personen", "Person"),
            ("Fraktionen", "Faction"),
            ("Personengruppen", "PersonGroup"),
            ("Parteien", "Party"),
            ("Drogenrouten", "DrugRoute"),
            ("Operationen", "Operation"),
            ("Vorgaenge", "Case"),
            ("Dokumente", "Document"),
            ("BibliothekDateien", "LibraryFile"),
        ];

        // releasable entries
        private static readonly (string Type, string Child, string Table, string Key)[] Entries =
        [
            ("Person", "PersonDoc", "PersonDoks", "PersonId"),
            ("Person", "Observation", "Observationen", "PersonId"),
            ("Person", "PersonPhoto", "PersonFotos", "PersonId"),
            ("Faction", "FactionPhoto", "FraktionFotos", "FraktionId"),
            ("PersonGroup", "PersonGroupPhoto", "PersonengruppeFotos", "PersonengruppeId"),
            ("Party", "PartyPhoto", "ParteiFotos", "ParteiId"),
            ("DrugRoute", "DrugRoutePhoto", "DrogenroutenFotos", "DrogenrouteId"),
            ("DrugRoute", "DrugRouteStation", "DrogenroutenStationen", "DrogenrouteId"),
        ];

        private static readonly (string Child, string Table)[] SharedEntries =
            [("Comment", "Kommentare"), ("Followup", "Wiedervorlagen"), ("Source", "Quellen")];

        /// <summary>Keeps the ids that change, so the move can be traced.</summary>
        public static IEnumerable<string> Backups(string now)
        {
            foreach (var (table, type) in Records)
            {
                yield return $"CREATE TABLE IF NOT EXISTS `{table}_Fap_Sicherung` AS SELECT `Id` FROM `{table}` WHERE {Affected(table, type, now)}";
            }
        }

        /// <summary>The move itself; the change stamp of a record stays.</summary>
        public static IEnumerable<string> Moves()
        {
            foreach (var (table, _) in Records)
            {
                yield return $"UPDATE `{table}` SET `Freigabe` = 4 WHERE `Freigabe` = 0 AND `Id` IN (SELECT `Id` FROM `{table}_Fap_Sicherung`)";
            }
        }

        /// <summary>Open records nothing leads outside from.</summary>
        public static string Affected(string table, string type, string now)
        {
            var id = $"`{table}`.`Id`";
            var keep = new List<string>();
            if (type != "LibraryFile")
            {
                keep.Add(Shared($"'{type}'", id, now));
                keep.Add(Rule(type, PartnerRuleScope.All));
                keep.Add($"`{table}`.`ErstelltVonId` IN (SELECT u.`Id` FROM `AspNetUsers` u WHERE u.`Partnerbehoerde` IS NOT NULL)");
                foreach (var (_, child, childTable, key) in Array.FindAll(Entries, e => e.Type == type))
                {
                    keep.Add($"EXISTS (SELECT 1 FROM `{childTable}` c WHERE c.`{key}` = {id} AND c.`IstGeloescht` = 0 AND {Shared($"'{child}'", "c.`Id`", now)})");
                }
                foreach (var (child, childTable) in SharedEntries)
                {
                    keep.Add($"EXISTS (SELECT 1 FROM `{childTable}` c WHERE c.`EntitaetTyp` = '{type}' AND c.`EntitaetId` = {id} " +
                        $"AND c.`IstGeloescht` = 0 AND {Shared($"'{child}'", "c.`Id`", now)})");
                }
            }
            if (type == "Person")
            {
                keep.Add($"({Rule("Person", PartnerRuleScope.BadFactionMembers)} AND EXISTS (SELECT 1 FROM `FraktionMitglieder` m JOIN `Fraktionen` f ON f.`Id` = m.`FraktionId` " +
                    $"WHERE m.`PersonId` = {id} AND m.`IstGeloescht` = 0 AND f.`IstBadfrak` = 1 AND f.`IstArchiviert` = 0 " +
                    "AND f.`IstGeloescht` = 0 AND f.`Freigabe` = 0))");
                // requested, live, captured
                keep.Add($"EXISTS (SELECT 1 FROM `OeffentlicheFahndungen` w WHERE w.`PersonId` = {id} AND w.`Status` IN (1, 2, 3) AND w.`IstGeloescht` = 0)");
                keep.Add($"EXISTS (SELECT 1 FROM `ErmittlungPersonen` p WHERE p.`PersonId` = {id} AND p.`IstGeloescht` = 0)");
                keep.Add($"EXISTS (SELECT 1 FROM `Anordnungen` a WHERE a.`PersonId` = {id} AND a.`ErmittlungId` IS NOT NULL AND a.`IstGeloescht` = 0)");
            }
            if (type == "Faction")
            {
                keep.Add($"(`{table}`.`IstBadfrak` = 1 AND `{table}`.`IstArchiviert` = 0 AND ({Rule("Faction", PartnerRuleScope.BadFactions)} OR {Rule("Person", PartnerRuleScope.BadFactionMembers)}))");
                keep.Add($"EXISTS (SELECT 1 FROM `OeffentlicheFraktionsprofile` o WHERE o.`FraktionId` = {id} AND o.`Status` = 1 AND o.`IstGeloescht` = 0)");
            }
            var open = $"`{table}`.`Freigabe` = 0";
            return keep.Count == 0 ? open : $"{open} AND NOT COALESCE({string.Join(" OR ", keep)}, 0)";
        }

        // agency, account, unit
        private static string Shared(string type, string id, string now)
        {
            string In(string table) => $"EXISTS (SELECT 1 FROM `{table}` s WHERE s.`EntitaetTyp` = {type} AND s.`EntitaetId` = {id} " +
                $"AND s.`IstGeloescht` = 0 AND (s.`GueltigBis` IS NULL OR s.`GueltigBis` > {now}))";
            return $"({In("PartnerFreigaben")} OR {In("PartnerEinheitFreigaben")})";
        }

        private static string Rule(string type, PartnerRuleScope scope)
        {
            string In(string table) => $"EXISTS (SELECT 1 FROM `{table}` r WHERE r.`EntitaetTyp` = '{type}' AND r.`Umfang` = {(int)scope})";
            return $"({In("PartnerRegelFreigaben")} OR {In("PartnerEinheitRegeln")})";
        }

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DDL commits implicitly
            foreach (var sql in Backups("UTC_TIMESTAMP()"))
            {
                migrationBuilder.Sql(sql, suppressTransaction: true);
            }

            // all or nothing
            foreach (var sql in Moves())
            {
                migrationBuilder.Sql(sql);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, _) in Records)
            {
                migrationBuilder.Sql($"UPDATE `{table}` SET `Freigabe` = 0 WHERE `Freigabe` = 4 AND `Id` IN (SELECT `Id` FROM `{table}_Fap_Sicherung`)");
            }
        }
    }
}
