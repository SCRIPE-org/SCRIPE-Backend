using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    commission_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    gateway = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gateway_order_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gateway_transaction_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    charge_started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_reconciled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionChargeAttempts", x => x.id);
                    table.ForeignKey(
                        name: "FK_CommissionChargeAttempts_CommissionInvoices_commission_invo~",
                        column: x => x.commission_invoice_id,
                        principalTable: "CommissionInvoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_commission_invoice_id_sequence",
                table: "CommissionChargeAttempts",
                columns: new[] { "commission_invoice_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_gateway_order_id",
                table: "CommissionChargeAttempts",
                column: "gateway_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_gateway_transaction_id",
                table: "CommissionChargeAttempts",
                column: "gateway_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_idempotency_key",
                table: "CommissionChargeAttempts",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_is_deleted",
                table: "CommissionChargeAttempts",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_status_charge_started_at",
                table: "CommissionChargeAttempts",
                columns: new[] { "status", "charge_started_at" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_tenant_id",
                table: "CommissionChargeAttempts",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionChargeAttempts");
        }
    }
}
