using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddBillingCheckoutEntities type.
    /// </summary>
    public partial class AddBillingCheckoutEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PendingSignupSessions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSIONID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EDITIONID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    BILLINGCYCLE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    CONTACTEMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    COMPANYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    STATUS = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TENANTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    STRIPEPAYMENTINTENTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_PendingSignupSessions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "StripeEventLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STRIPEEVENTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    STATUS = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_StripeEventLogs", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_CONTACTEMAIL",
                table: "PendingSignupSessions",
                column: "CONTACTEMAIL");

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_ISDELETED",
                table: "PendingSignupSessions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_PendingSignupSessions_SESSIONID",
                table: "PendingSignupSessions",
                column: "SESSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_ISDELETED",
                table: "StripeEventLogs",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_STRIPEEVENTID",
                table: "StripeEventLogs",
                column: "STRIPEEVENTID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PendingSignupSessions");

            migrationBuilder.DropTable(
                name: "StripeEventLogs");
        }
    }
}
