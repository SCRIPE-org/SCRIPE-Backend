using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPostBillingCommissionSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "commission_invoice_grace_days",
                table: "ConnectPlatformSettings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "commission_invoice_threshold_amount",
                table: "ConnectPlatformSettings",
                type: "numeric(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CommissionInvoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sequence_number = table.Column<int>(type: "integer", nullable: false),
                    period_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    total_commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    due_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    charge_gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    charge_gateway_tx_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    auto_charge_attempts = table.Column<int>(type: "integer", nullable: false),
                    last_charge_attempt_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_charge_failure_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    next_retry_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trigger = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionInvoices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "GatewayPriceMappings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_price_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gateway_product_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gateway_plan_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gateway_metadata = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_verified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_GatewayPriceMappings", x => x.id);
                    table.ForeignKey(
                        name: "FK_GatewayPriceMappings_EditionPrices_edition_price_id",
                        column: x => x.edition_price_id,
                        principalTable: "EditionPrices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CommissionLedgerEntries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commission_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gateway_transaction_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gross_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    commission_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    commission_invoice_id1 = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionLedgerEntries", x => x.id);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invoi~",
                        column: x => x.commission_invoice_id,
                        principalTable: "CommissionInvoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invo~1",
                        column: x => x.commission_invoice_id1,
                        principalTable: "CommissionInvoices",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_invoice_number",
                table: "CommissionInvoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_status_next_retry_at",
                table: "CommissionInvoices",
                columns: new[] { "status", "next_retry_at" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_tenant_id_status",
                table: "CommissionInvoices",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id1",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id1");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_gateway_transaction_id",
                table: "CommissionLedgerEntries",
                column: "gateway_transaction_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_status",
                table: "CommissionLedgerEntries",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_tenant_id_status",
                table: "CommissionLedgerEntries",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_edition_price_id_gateway",
                table: "GatewayPriceMappings",
                columns: new[] { "edition_price_id", "gateway" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_gateway_plan_id",
                table: "GatewayPriceMappings",
                column: "gateway_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_gateway_product_id",
                table: "GatewayPriceMappings",
                column: "gateway_product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionLedgerEntries");

            migrationBuilder.DropTable(
                name: "GatewayPriceMappings");

            migrationBuilder.DropTable(
                name: "CommissionInvoices");

            migrationBuilder.DropColumn(
                name: "commission_invoice_grace_days",
                table: "ConnectPlatformSettings");

            migrationBuilder.DropColumn(
                name: "commission_invoice_threshold_amount",
                table: "ConnectPlatformSettings");
        }
    }
}
