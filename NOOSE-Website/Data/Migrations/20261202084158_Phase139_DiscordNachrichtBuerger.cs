using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase139_DiscordNachrichtBuerger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DiscordNachricht",
                table: "Tickets",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DiscordNachricht",
                table: "Hinweise",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DiscordNachricht",
                table: "FahndungEinsprueche",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiscordNachricht",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "DiscordNachricht",
                table: "Hinweise");

            migrationBuilder.DropColumn(
                name: "DiscordNachricht",
                table: "FahndungEinsprueche");
        }
    }
}
