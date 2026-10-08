using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPaymobEventLog type.
    /// </summary>
    public partial class AddPaymobEventLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymobEventLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYMOBEVENTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    STATUS = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ATTEMPTCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 1),
                    SAFEMETADATAJSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    PROCESSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymobEventLogs", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_ISDELETED",
                table: "PaymobEventLogs",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_PAYMOBEVENTID",
                table: "PaymobEventLogs",
                column: "PAYMOBEVENTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymobEventLogs_STATUS_PROCESSEDAT",
                table: "PaymobEventLogs",
                columns: new[] { "STATUS", "PROCESSEDAT" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymobEventLogs");
        }
    }
}
