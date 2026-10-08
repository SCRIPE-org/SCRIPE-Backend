using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFinanceInvoiceAdjustments type.
    /// </summary>
    public partial class AddFinanceInvoiceAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "adjustment_amount",
                table: "customer_invoices",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "customer_invoice_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    replacement_price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    transition_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    adjusted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    adjusted_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_customer_invoice_adjustments", x => x.id);
                    table.ForeignKey(
                        name: "FK_customer_invoice_adjustments_customer_invoices_customer_inv~",
                        column: x => x.customer_invoice_id,
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_customer_invoice_id",
                table: "customer_invoice_adjustments",
                column: "customer_invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_tenant_id_customer_invoice_id_~",
                table: "customer_invoice_adjustments",
                columns: new[] { "tenant_id", "customer_invoice_id", "adjusted_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_tenant_id_replacement_price_sn~",
                table: "customer_invoice_adjustments",
                columns: new[] { "tenant_id", "replacement_price_snapshot_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "customer_invoice_adjustments");

            migrationBuilder.DropColumn(
                name: "adjustment_amount",
                table: "customer_invoices");
        }
    }
}
