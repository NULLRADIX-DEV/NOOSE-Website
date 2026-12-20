using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase152_Degradierungen : Migration
    {
        /// <summary>Approved requests that lowered the rank.</summary>
        public const string Where = "`Alt` IS NOT NULL AND `Neu` < `Alt`";

        /// <summary>Relabels them as demotions.</summary>
        public const string Relabel =
            "UPDATE `AgentDienstgradVerlaeufe` SET `Grund` = 'Degradierung' WHERE `Grund` = 'Beförderung' AND " + Where;

        /// <summary>Puts the old label back.</summary>
        public const string Restore =
            "UPDATE `AgentDienstgradVerlaeufe` SET `Grund` = 'Beförderung' WHERE `Grund` = 'Degradierung' AND " + Where;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Relabel);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Restore);
    }
}
