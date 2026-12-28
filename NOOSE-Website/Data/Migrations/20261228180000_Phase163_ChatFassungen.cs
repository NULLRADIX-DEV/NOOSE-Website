using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Earlier wordings of taskforce chat messages.</summary>
    public partial class Phase163_ChatFassungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskforceNachrichtFassungen",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NachrichtId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Text = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VerfasstAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErsetztAm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskforceNachrichtFassungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaskforceNachrichtFassungen_TaskforceNachrichten_NachrichtId",
                        column: x => x.NachrichtId,
                        principalTable: "TaskforceNachrichten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_TaskforceNachrichtFassungen_NachrichtId_ErsetztAm",
                table: "TaskforceNachrichtFassungen",
                columns: new[] { "NachrichtId", "ErsetztAm" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskforceNachrichtFassungen");
        }
    }
}
