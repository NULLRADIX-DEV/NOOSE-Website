using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase154_Sicherheitsfreigaben : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Vorgaenge",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Personengruppen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Personen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Parteien",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Operationen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Fraktionen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Drogenrouten",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "Dokumente",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Freigabe",
                table: "BibliothekDateien",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AgentSicherheitsfreigaben",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AgentId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Programm = table.Column<int>(type: "int", nullable: false),
                    ErteiltVonId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ErteiltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    GueltigBis = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Begruendung = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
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
                    table.PrimaryKey("PK_AgentSicherheitsfreigaben", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgentSicherheitsfreigaben_AspNetUsers_AgentId",
                        column: x => x.AgentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AgentSicherheitsfreigaben_AspNetUsers_ErteiltVonId",
                        column: x => x.ErteiltVonId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SapFreigaben",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EntitaetTyp = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EntitaetId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AgentId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ErteiltVonId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ErteiltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErstelltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErstelltVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GeaendertAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GeaendertVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SapFreigaben", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SapFreigaben_AspNetUsers_AgentId",
                        column: x => x.AgentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SapFreigaben_AspNetUsers_ErteiltVonId",
                        column: x => x.ErteiltVonId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AgentSicherheitsfreigaben_AgentId_Programm",
                table: "AgentSicherheitsfreigaben",
                columns: new[] { "AgentId", "Programm" });

            migrationBuilder.CreateIndex(
                name: "IX_AgentSicherheitsfreigaben_ErteiltVonId",
                table: "AgentSicherheitsfreigaben",
                column: "ErteiltVonId");

            migrationBuilder.CreateIndex(
                name: "IX_SapFreigaben_AgentId",
                table: "SapFreigaben",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_SapFreigaben_EntitaetTyp_EntitaetId_AgentId",
                table: "SapFreigaben",
                columns: new[] { "EntitaetTyp", "EntitaetId", "AgentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SapFreigaben_ErteiltVonId",
                table: "SapFreigaben",
                column: "ErteiltVonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentSicherheitsfreigaben");

            migrationBuilder.DropTable(
                name: "SapFreigaben");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Vorgaenge");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Personengruppen");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Personen");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Parteien");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Operationen");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Fraktionen");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Drogenrouten");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "Dokumente");

            migrationBuilder.DropColumn(
                name: "Freigabe",
                table: "BibliothekDateien");
        }
    }
}
