using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase141_Fragenpool : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Bereich",
                table: "BewerbungTestFragen",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Kategorie",
                table: "BewerbungTestFragen",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "Teilpunkte",
                table: "BewerbungTestFragen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AgentTestGezogeneFragen",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AssignmentId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    QuestionId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Versuch = table.Column<int>(type: "int", nullable: false),
                    Sortierung = table.Column<int>(type: "int", nullable: false),
                    GezogenAm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentTestGezogeneFragen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgentTestGezogeneFragen_AgentTestZuweisungen_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "AgentTestZuweisungen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AgentTestGezogeneFragen_BewerbungTestFragen_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "BewerbungTestFragen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BewerbungTestZiehungsregeln",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TestId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kategorie = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Anzahl = table.Column<int>(type: "int", nullable: false),
                    Sortierung = table.Column<int>(type: "int", nullable: false),
                    ErstelltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErstelltVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GeaendertAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GeaendertVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IstGeloescht = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    GeloeschtAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GeloeschtVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BewerbungTestZiehungsregeln", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BewerbungTestZiehungsregeln_BewerbungTests_TestId",
                        column: x => x.TestId,
                        principalTable: "BewerbungTests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_BewerbungTestFragen_TestId_Kategorie",
                table: "BewerbungTestFragen",
                columns: new[] { "TestId", "Kategorie" });

            migrationBuilder.CreateIndex(
                name: "IX_AgentTestGezogeneFragen_AssignmentId_Versuch_QuestionId",
                table: "AgentTestGezogeneFragen",
                columns: new[] { "AssignmentId", "Versuch", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgentTestGezogeneFragen_QuestionId",
                table: "AgentTestGezogeneFragen",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_BewerbungTestZiehungsregeln_TestId_Sortierung",
                table: "BewerbungTestZiehungsregeln",
                columns: new[] { "TestId", "Sortierung" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentTestGezogeneFragen");

            migrationBuilder.DropTable(
                name: "BewerbungTestZiehungsregeln");

            migrationBuilder.DropIndex(
                name: "IX_BewerbungTestFragen_TestId_Kategorie",
                table: "BewerbungTestFragen");

            migrationBuilder.DropColumn(
                name: "Bereich",
                table: "BewerbungTestFragen");

            migrationBuilder.DropColumn(
                name: "Kategorie",
                table: "BewerbungTestFragen");

            migrationBuilder.DropColumn(
                name: "Teilpunkte",
                table: "BewerbungTestFragen");
        }
    }
}
