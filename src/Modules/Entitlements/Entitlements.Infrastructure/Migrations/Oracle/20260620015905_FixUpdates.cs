using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the FixUpdates type.
    /// </summary>
    public partial class FixUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "BODYTEXT",
                table: "LeadCommunicationLogs",
                type: "CLOB",
                maxLength: 8000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 8000);

            migrationBuilder.CreateTable(
                name: "RecurringBillingAttempts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECTTYPE = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    IDEMPOTENCYKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    BILLINGPERIODENDUTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    ATTEMPTCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAYORDERID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GATEWAYTRANSACTIONID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    FAILUREREASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CHARGESTARTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTRECONCILEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONCURRENCYSTAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_RecurringBillingAttempts", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GATEWAY_STATUS_CHARGESTARTEDAT",
                table: "RecurringBillingAttempts",
                columns: new[] { "GATEWAY", "STATUS", "CHARGESTARTEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GATEWAYORDERID",
                table: "RecurringBillingAttempts",
                column: "GATEWAYORDERID");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GATEWAYTRANSACTIONID",
                table: "RecurringBillingAttempts",
                column: "GATEWAYTRANSACTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_IDEMPOTENCYKEY",
                table: "RecurringBillingAttempts",
                column: "IDEMPOTENCYKEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_ISDELETED",
                table: "RecurringBillingAttempts",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_SUBSCRIPTIONID_BILLINGPERIODENDUTC",
                table: "RecurringBillingAttempts",
                columns: new[] { "SUBSCRIPTIONID", "BILLINGPERIODENDUTC" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_TENANTID",
                table: "RecurringBillingAttempts",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurringBillingAttempts");

            migrationBuilder.AlterColumn<string>(
                name: "BODYTEXT",
                table: "LeadCommunicationLogs",
                type: "VARCHAR2(4000)",
                maxLength: 8000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB",
                oldMaxLength: 8000);
        }
    }
}
