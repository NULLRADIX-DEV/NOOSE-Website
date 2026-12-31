using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Marks on photos of a person, and whether a stored day has a time of day.</summary>
    public partial class Phase166_FotoMarkierungen : Migration
    {
        /// <summary>Tables and columns that say it; empty means entered before this step.</summary>
        public static readonly (string Table, string Column)[] Clocks =
        [
            ("AgentEntfuehrungen", "FreilassungMitUhrzeit"), ("ErmittlungBeweismittel", "MitUhrzeit"),
            ("ErmittlungVernehmungen", "MitUhrzeit"), ("InformantTreffen", "MitUhrzeit"), ("Observationen", "EndeMitUhrzeit"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Markierungen",
                table: "PersonFotos",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            foreach (var (table, column) in Clocks)
            {
                migrationBuilder.AddColumn<bool>(
                    name: column,
                    table: table,
                    type: "tinyint(1)",
                    nullable: true);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, column) in Clocks)
            {
                migrationBuilder.DropColumn(name: column, table: table);
            }

            migrationBuilder.DropColumn(name: "Markierungen", table: "PersonFotos");
        }
    }
}
