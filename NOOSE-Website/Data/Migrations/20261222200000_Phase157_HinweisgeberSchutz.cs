using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Marks findings that rest only on anonymous tips.</summary>
    public partial class Phase157_HinweisgeberSchutz : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IdentitaetVerborgen",
                table: "AuffaelligkeitMeldungen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdentitaetVerborgen",
                table: "AuffaelligkeitMeldungen");
        }
    }
}
