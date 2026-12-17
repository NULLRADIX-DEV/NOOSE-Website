using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase150_ZugriffsIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ZugriffsLogs_Fenster",
                table: "ZugriffsLogs",
                columns: new[] { "Zeitpunkt", "AgentId", "AgentName", "EntitaetTyp", "EntitaetId" });

            migrationBuilder.DropIndex(
                name: "IX_ZugriffsLogs_Zeitpunkt",
                table: "ZugriffsLogs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ZugriffsLogs_Zeitpunkt",
                table: "ZugriffsLogs",
                column: "Zeitpunkt");

            migrationBuilder.DropIndex(
                name: "IX_ZugriffsLogs_Fenster",
                table: "ZugriffsLogs");
        }
    }
}
