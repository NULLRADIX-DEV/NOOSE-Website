using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase148_Ladezeiten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LadezeitTage",
                columns: table => new
                {
                    Tag = table.Column<DateOnly>(type: "date", nullable: false),
                    Art = table.Column<int>(type: "int", nullable: false),
                    Schluessel = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Build = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Stufe = table.Column<int>(type: "int", nullable: false),
                    Anzahl = table.Column<long>(type: "bigint", nullable: false),
                    SummeFertigMs = table.Column<long>(type: "bigint", nullable: false),
                    SummeErsteMs = table.Column<long>(type: "bigint", nullable: false),
                    SummeAbfragen = table.Column<long>(type: "bigint", nullable: false),
                    SummeDbMs = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LadezeitTage", x => new { x.Tag, x.Art, x.Schluessel, x.Build, x.Stufe });
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_LadezeitTage_Build_Tag",
                table: "LadezeitTage",
                columns: new[] { "Build", "Tag" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LadezeitTage");
        }
    }
}
