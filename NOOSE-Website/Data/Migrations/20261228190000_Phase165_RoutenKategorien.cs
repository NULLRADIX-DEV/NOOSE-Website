using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Categories of routes, and what a decision did to the case of an application.</summary>
    public partial class Phase165_RoutenKategorien : Migration
    {
        /// <summary>The three categories to start with; fixed ids, so a removed one never comes back.</summary>
        public const string Starters = """
            INSERT INTO RoutenKategorien (Id, Name, Reihenfolge, ErstelltAm) VALUES
                ('6d0c1f0e-52a7-4c1b-9d55-0f3a7b1e0001', 'Drogen', 0, '2026-12-28 19:00:00'),
                ('6d0c1f0e-52a7-4c1b-9d55-0f3a7b1e0002', 'Schwarzgeld', 1, '2026-12-28 19:00:00'),
                ('6d0c1f0e-52a7-4c1b-9d55-0f3a7b1e0003', 'Waffen', 2, '2026-12-28 19:00:00');
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoutenKategorien",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    ErstelltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErstelltVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GeaendertAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    GeaendertVonId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoutenKategorien", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql(Starters);

            migrationBuilder.AddColumn<string>(
                name: "KategorieId",
                table: "Drogenrouten",
                type: "varchar(255)",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Drogenrouten_KategorieId",
                table: "Drogenrouten",
                column: "KategorieId");

            migrationBuilder.AddForeignKey(
                name: "FK_Drogenrouten_RoutenKategorien_KategorieId",
                table: "Drogenrouten",
                column: "KategorieId",
                principalTable: "RoutenKategorien",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddColumn<DateTime>(
                name: "VorgangGeschlossenAm",
                table: "Bewerbungen",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VorgangStatusVorher",
                table: "Bewerbungen",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VorgangStatusVorher",
                table: "Bewerbungen");

            migrationBuilder.DropColumn(
                name: "VorgangGeschlossenAm",
                table: "Bewerbungen");

            migrationBuilder.DropForeignKey(
                name: "FK_Drogenrouten_RoutenKategorien_KategorieId",
                table: "Drogenrouten");

            migrationBuilder.DropIndex(
                name: "IX_Drogenrouten_KategorieId",
                table: "Drogenrouten");

            migrationBuilder.DropColumn(
                name: "KategorieId",
                table: "Drogenrouten");

            migrationBuilder.DropTable(
                name: "RoutenKategorien");
        }
    }
}
