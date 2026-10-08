using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFinanceReceiptsRefundsAndReservationIdempotency type.
    /// </summary>
    public partial class AddFinanceReceiptsRefundsAndReservationIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_reservation_id",
                table: "customer_invoices");

            migrationBuilder.CreateTable(
                name: "payment_receipts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    issued_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    issued_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    acknowledgement_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_payment_receipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_receipts_recorded_payments_recorded_payment_id",
                        column: x => x.recorded_payment_id,
                        principalTable: "recorded_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_refunds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency_code = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    refunded_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    refunded_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    external_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_payment_refunds", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_refunds_customer_invoices_customer_invoice_id",
                        column: x => x.customer_invoice_id,
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_refunds_recorded_payments_recorded_payment_id",
                        column: x => x.recorded_payment_id,
                        principalTable: "recorded_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_reservation_id",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "reservation_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_recorded_payment_id",
                table: "payment_receipts",
                column: "recorded_payment_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_idempotency_key",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_receipt_number",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "receipt_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_recorded_payment_id",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "recorded_payment_id" });

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_customer_invoice_id",
                table: "payment_refunds",
                column: "customer_invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_recorded_payment_id",
                table: "payment_refunds",
                column: "recorded_payment_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_tenant_id_idempotency_key",
                table: "payment_refunds",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_tenant_id_recorded_payment_id_customer_invo~",
                table: "payment_refunds",
                columns: new[] { "tenant_id", "recorded_payment_id", "customer_invoice_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_receipts");

            migrationBuilder.DropTable(
                name: "payment_refunds");

            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_reservation_id",
                table: "customer_invoices");

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_reservation_id",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "reservation_id" });
        }
    }
}
