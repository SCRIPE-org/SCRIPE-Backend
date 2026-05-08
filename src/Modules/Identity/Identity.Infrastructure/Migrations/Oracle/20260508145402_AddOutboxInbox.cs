using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddOutboxInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "INBOXMESSAGES",
                columns: table => new
                {
                    EVENTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLERNAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOXMESSAGES", x => new { x.EVENTID, x.HANDLERNAME });
                });

            migrationBuilder.CreateTable(
                name: "OUTBOXMESSAGES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURREDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOXMESSAGES", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_ProcessedOn",
                table: "INBOXMESSAGES",
                column: "PROCESSEDON");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedOn",
                table: "OUTBOXMESSAGES",
                column: "PROCESSEDON");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "INBOXMESSAGES");

            migrationBuilder.DropTable(
                name: "OUTBOXMESSAGES");
        }
    }
}
