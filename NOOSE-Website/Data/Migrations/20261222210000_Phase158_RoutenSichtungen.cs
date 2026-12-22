using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Sightings on drug routes.</summary>
    public partial class Phase158_RoutenSichtungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DrogenroutenSichtungen",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DrogenrouteId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StationId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GesichtetAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Personenzahl = table.Column<int>(type: "int", nullable: false),
                    Notiz = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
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
                    table.PrimaryKey("PK_DrogenroutenSichtungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DrogenroutenSichtungen_DrogenroutenStationen_StationId",
                        column: x => x.StationId,
                        principalTable: "DrogenroutenStationen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DrogenroutenSichtungen_Drogenrouten_DrogenrouteId",
                        column: x => x.DrogenrouteId,
                        principalTable: "Drogenrouten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DrogenroutenSichtungen_DrogenrouteId_GesichtetAm",
                table: "DrogenroutenSichtungen",
                columns: new[] { "DrogenrouteId", "GesichtetAm" });

            migrationBuilder.CreateIndex(
                name: "IX_DrogenroutenSichtungen_StationId",
                table: "DrogenroutenSichtungen",
                column: "StationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DrogenroutenSichtungen");
        }
    }
}
