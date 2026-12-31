using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Time of day and lead of a reminder; existing ones stay whole days.</summary>
    public partial class Phase164_ReminderMitUhrzeit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MitUhrzeit",
                table: "Wiedervorlagen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "VorlaufMinuten",
                table: "Wiedervorlagen",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MitUhrzeit",
                table: "Wiedervorlagen");

            migrationBuilder.DropColumn(
                name: "VorlaufMinuten",
                table: "Wiedervorlagen");
        }
    }
}
