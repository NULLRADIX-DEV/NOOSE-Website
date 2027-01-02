using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Colours, letters and movement of slides.</summary>
    public partial class Phase170_Foliengestaltung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Farbwelt",
                table: "Praesentationen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Schriftart",
                table: "Praesentationen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Uebergang",
                table: "Praesentationen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Tempo",
                table: "Praesentationen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Farbwelt",
                table: "PraesentationFolien",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Uebergang",
                table: "PraesentationFolien",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Ausrichtung",
                table: "PraesentationFolien",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Aufbau",
                table: "PraesentationFolien",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "BildAlsHintergrund",
                table: "PraesentationFolien",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Farbwelt",
                table: "Praesentationen");

            migrationBuilder.DropColumn(
                name: "Schriftart",
                table: "Praesentationen");

            migrationBuilder.DropColumn(
                name: "Uebergang",
                table: "Praesentationen");

            migrationBuilder.DropColumn(
                name: "Tempo",
                table: "Praesentationen");

            migrationBuilder.DropColumn(
                name: "Farbwelt",
                table: "PraesentationFolien");

            migrationBuilder.DropColumn(
                name: "Uebergang",
                table: "PraesentationFolien");

            migrationBuilder.DropColumn(
                name: "Ausrichtung",
                table: "PraesentationFolien");

            migrationBuilder.DropColumn(
                name: "Aufbau",
                table: "PraesentationFolien");

            migrationBuilder.DropColumn(
                name: "BildAlsHintergrund",
                table: "PraesentationFolien");
        }
    }
}
