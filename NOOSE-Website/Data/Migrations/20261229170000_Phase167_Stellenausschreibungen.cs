using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Single job postings, and which one an application answers.</summary>
    public partial class Phase167_Stellenausschreibungen : Migration
    {
        /// <summary>The first posting; it takes over the requirements the career page showed until now.</summary>
        public const string FirstPosting = """
            INSERT INTO Stellenausschreibungen
                (Id, Kurzname, Titel, Kurztext, Art, Zielgruppe, Status, Standort, Dauer, Verguetung, Aufgaben, Auswahlschritte,
                 Angebot, AnforderungenJson, Reihenfolge, ErstelltAm)
            SELECT '6d0c1f0e-52a7-4c1b-9d55-0f3a7b1e0167', 'ausbildung-zum-special-agent', 'Ausbildung zum Special Agent',
                'Fundierte Ausbildung, spannende Ermittlungen und ein starkes Team.', 0, 1, 1, 'Los Santos', 'Bis zu einem Monat',
                '3.000 $ pauschal',
                'Ausbildung in Kriminaltechnik, Observation, Cyber-Ermittlungen und Strafrecht
            Praxiseinsätze in den Fachreferaten
            Taktisches Einsatztraining, Schießausbildung und Fahrtraining
            Fallbearbeitung, Protokolle und Ermittlungsakten',
                'Bewerbung
            Sicherheitsüberprüfung
            Eignungstest
            Gespräch
            Entscheidung',
                'Übernahme als Special Agent nach bestandener Ausbildung
            Volle Dienstausstattung mit Tablet und Dienst-Notebook
            Betriebliches Gesundheitsmanagement und Fitnessförderung
            Flexible Arbeitszeiten im Innendienst und Zulagen im Außendienst',
                (SELECT JSON_EXTRACT(Wert, '$.Items') FROM SystemEinstellungen WHERE Schluessel = 'KarriereAnforderungen'),
                0, '2026-12-29 17:00:00';
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Stellenausschreibungen",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kurzname = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Titel = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kurztext = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Art = table.Column<int>(type: "int", nullable: false),
                    Zielgruppe = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Einheit = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Standort = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Dauer = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Verguetung = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Frist = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Aufgaben = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Auswahlschritte = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Angebot = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AnforderungenJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    VeroeffentlichtAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ErstelltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErstelltVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GeaendertAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GeaendertVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table => table.PrimaryKey("PK_Stellenausschreibungen", x => x.Id))
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Stellenausschreibungen_Kurzname",
                table: "Stellenausschreibungen",
                column: "Kurzname",
                unique: true);

            migrationBuilder.Sql(FirstPosting);

            migrationBuilder.AddColumn<string>(
                name: "StelleId",
                table: "Bewerbungen",
                type: "varchar(255)",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "StelleTitel",
                table: "Bewerbungen",
                type: "varchar(120)",
                maxLength: 120,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IstIntern",
                table: "Bewerbungen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Bewerbungen_StelleId",
                table: "Bewerbungen",
                column: "StelleId");

            migrationBuilder.AddForeignKey(
                name: "FK_Bewerbungen_Stellenausschreibungen_StelleId",
                table: "Bewerbungen",
                column: "StelleId",
                principalTable: "Stellenausschreibungen",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bewerbungen_Stellenausschreibungen_StelleId",
                table: "Bewerbungen");

            migrationBuilder.DropIndex(
                name: "IX_Bewerbungen_StelleId",
                table: "Bewerbungen");

            migrationBuilder.DropColumn(
                name: "IstIntern",
                table: "Bewerbungen");

            migrationBuilder.DropColumn(
                name: "StelleTitel",
                table: "Bewerbungen");

            migrationBuilder.DropColumn(
                name: "StelleId",
                table: "Bewerbungen");

            migrationBuilder.DropTable(
                name: "Stellenausschreibungen");
        }
    }
}
