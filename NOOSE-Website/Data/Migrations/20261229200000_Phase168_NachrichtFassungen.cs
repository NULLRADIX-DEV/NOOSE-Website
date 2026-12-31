using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Earlier wordings of every message, and which lines the system wrote itself.</summary>
    public partial class Phase168_NachrichtFassungen : Migration
    {
        /// <summary>The trace of a reopened application.</summary>
        public const string ReopenTraces = """
            UPDATE BewerbungNachrichten SET IstAutomatisch = 1
            WHERE Zielgruppe = 0 AND Text LIKE 'Bewerbung wieder geöffnet (%';
            """;

        /// <summary>The confirmation of a ticket shares its time with the opening message.</summary>
        public const string TicketConfirmations = """
            UPDATE TicketNachrichten SET IstAutomatisch = 1
            WHERE Id IN (SELECT Id FROM (
                SELECT a.Id FROM TicketNachrichten a
                INNER JOIN TicketNachrichten b ON b.TicketId = a.TicketId AND b.ErstelltAm = a.ErstelltAm AND b.VonBuerger = 1
                WHERE a.VonBuerger = 0 AND a.Zielgruppe = 1) bestaetigt);
            """;

        /// <summary>A confirmation shares its time with the tip; the reward line is known by its words.</summary>
        public const string TipLines = """
            UPDATE HinweisNachrichten SET IstAutomatisch = 1
            WHERE VonBuerger = 0 AND Zielgruppe = 1 AND (Text LIKE 'Ihr Hinweis hat zur Ergreifung geführt. Belohnung: %'
                OR Id IN (SELECT Id FROM (
                    SELECT a.Id FROM HinweisNachrichten a
                    INNER JOIN Hinweise h ON h.Id = a.HinweisId AND h.ErstelltAm = a.ErstelltAm) bestaetigt));
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NachrichtFassungen",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BewerbungNachrichtId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TicketNachrichtId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HinweisNachrichtId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AdminChatId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KommentarId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FeedbackId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Text = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IstHtml = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    VerfasstAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ErsetztAm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NachrichtFassungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_BewerbungNachrichten_BewerbungNachrichtId",
                        column: x => x.BewerbungNachrichtId,
                        principalTable: "BewerbungNachrichten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_TicketNachrichten_TicketNachrichtId",
                        column: x => x.TicketNachrichtId,
                        principalTable: "TicketNachrichten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_HinweisNachrichten_HinweisNachrichtId",
                        column: x => x.HinweisNachrichtId,
                        principalTable: "HinweisNachrichten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_AdministrationNachrichten_AdminChatId",
                        column: x => x.AdminChatId,
                        principalTable: "AdministrationNachrichten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_Kommentare_KommentarId",
                        column: x => x.KommentarId,
                        principalTable: "Kommentare",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NachrichtFassungen_FeedbackMeldungen_FeedbackId",
                        column: x => x.FeedbackId,
                        principalTable: "FeedbackMeldungen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_BewerbungNachrichtId",
                table: "NachrichtFassungen",
                column: "BewerbungNachrichtId");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_TicketNachrichtId",
                table: "NachrichtFassungen",
                column: "TicketNachrichtId");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_HinweisNachrichtId",
                table: "NachrichtFassungen",
                column: "HinweisNachrichtId");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_AdminChatId",
                table: "NachrichtFassungen",
                column: "AdminChatId");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_KommentarId",
                table: "NachrichtFassungen",
                column: "KommentarId");

            migrationBuilder.CreateIndex(
                name: "IX_NachrichtFassungen_FeedbackId",
                table: "NachrichtFassungen",
                column: "FeedbackId");

            migrationBuilder.AddColumn<bool>(
                name: "IstAutomatisch",
                table: "BewerbungNachrichten",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IstAutomatisch",
                table: "TicketNachrichten",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IstAutomatisch",
                table: "HinweisNachrichten",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(ReopenTraces);
            migrationBuilder.Sql(TicketConfirmations);
            migrationBuilder.Sql(TipLines);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IstAutomatisch",
                table: "HinweisNachrichten");

            migrationBuilder.DropColumn(
                name: "IstAutomatisch",
                table: "TicketNachrichten");

            migrationBuilder.DropColumn(
                name: "IstAutomatisch",
                table: "BewerbungNachrichten");

            migrationBuilder.DropTable(
                name: "NachrichtFassungen");
        }
    }
}
