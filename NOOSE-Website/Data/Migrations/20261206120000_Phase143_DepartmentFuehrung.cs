using Microsoft.EntityFrameworkCore.Migrations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase143_DepartmentFuehrung : Migration
    {
        /// <summary>Rows the cleanup touches, the leadership with a department.</summary>
        public static readonly string Where =
            $"`Dienstgrad` >= {(int)DepartmentRules.CeilingRank} AND `Department` IS NOT NULL";

        /// <summary>Copy of the cleared departments.</summary>
        public static readonly string Backup =
            $"CREATE TABLE IF NOT EXISTS `AspNetUsers_DepartmentFuehrung_Sicherung` AS SELECT `Id`, `Department` FROM `AspNetUsers` WHERE {Where}";

        /// <summary>Clears the department and renews the stamp so the claim follows.</summary>
        public static readonly string Clear =
            $"UPDATE `AspNetUsers` SET `Department` = NULL, `SecurityStamp` = UPPER(REPLACE(UUID(), '-', '')) WHERE {Where}";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // DDL commits implicitly
            migrationBuilder.Sql(Backup, suppressTransaction: true);
            migrationBuilder.Sql(Clear);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // restore from backup table
        }
    }
}
