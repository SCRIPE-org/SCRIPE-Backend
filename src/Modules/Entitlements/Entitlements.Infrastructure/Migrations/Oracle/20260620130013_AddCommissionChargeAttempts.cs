using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCommissionChargeAttempts type.
    /// </summary>
    public partial class AddCommissionChargeAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommissionChargeAttempts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    COMMISSIONINVOICEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SEQUENCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    IDEMPOTENCYKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,3)", precision: 18, scale: 3, nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_CommissionChargeAttempts", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CommissionChargeAttempts_CommissionInvoices_COMMISSIONINVOICEID",
                        column: x => x.COMMISSIONINVOICEID,
                        principalTable: "CommissionInvoices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_COMMISSIONINVOICEID_SEQUENCE",
                table: "CommissionChargeAttempts",
                columns: new[] { "COMMISSIONINVOICEID", "SEQUENCE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GATEWAYORDERID",
                table: "CommissionChargeAttempts",
                column: "GATEWAYORDERID");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GATEWAYTRANSACTIONID",
                table: "CommissionChargeAttempts",
                column: "GATEWAYTRANSACTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_IDEMPOTENCYKEY",
                table: "CommissionChargeAttempts",
                column: "IDEMPOTENCYKEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_ISDELETED",
                table: "CommissionChargeAttempts",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_STATUS_CHARGESTARTEDAT",
                table: "CommissionChargeAttempts",
                columns: new[] { "STATUS", "CHARGESTARTEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_TENANTID",
                table: "CommissionChargeAttempts",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionChargeAttempts");
        }
    }
}
