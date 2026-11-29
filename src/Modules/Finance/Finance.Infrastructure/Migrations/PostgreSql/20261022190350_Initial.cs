using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "finance");

            migrationBuilder.CreateTable(
                name: "customer_invoices",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    customer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    schedulable_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    subtotal_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    tax_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    total_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    adjustment_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false,
                        defaultValue: 0m
                    ),
                    paid_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    issued_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    due_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    source = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    source_reference = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_invoices", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "finance",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "recorded_payments",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    method = table.Column<int>(type: "integer", nullable: false),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    allocated_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    payer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    schedulable_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    recorded_by_actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    external_reference = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recorded_payments", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "customer_invoice_adjustments",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    replacement_price_snapshot_id = table.Column<Guid>(
                        type: "uuid",
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    transition_code = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    adjusted_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    adjusted_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_invoice_adjustments", x => x.id);
                    table.ForeignKey(
                        name: "FK_customer_invoice_adjustments_customer_invoices_customer_inv~",
                        column: x => x.customer_invoice_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "customer_invoice_lines",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    line_type = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    unit_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    tax_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    total_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    price_snapshot_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_invoice_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_customer_invoice_lines_customer_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payment_allocations",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    allocated_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_allocations", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_allocations_customer_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_payment_allocations_recorded_payments_payment_id",
                        column: x => x.payment_id,
                        principalSchema: "finance",
                        principalTable: "recorded_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payment_receipts",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receipt_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    issued_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    issued_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    acknowledgement_notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_receipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_receipts_recorded_payments_recorded_payment_id",
                        column: x => x.recorded_payment_id,
                        principalSchema: "finance",
                        principalTable: "recorded_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payment_refunds",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorded_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    refunded_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    refunded_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    external_reference = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_refunds", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_refunds_customer_invoices_customer_invoice_id",
                        column: x => x.customer_invoice_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_payment_refunds_recorded_payments_recorded_payment_id",
                        column: x => x.recorded_payment_id,
                        principalSchema: "finance",
                        principalTable: "recorded_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_customer_invoice_id",
                schema: "finance",
                table: "customer_invoice_adjustments",
                column: "customer_invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_tenant_id_customer_invoice_id_~",
                schema: "finance",
                table: "customer_invoice_adjustments",
                columns: new[] { "tenant_id", "customer_invoice_id", "adjusted_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_adjustments_tenant_id_replacement_price_sn~",
                schema: "finance",
                table: "customer_invoice_adjustments",
                columns: new[] { "tenant_id", "replacement_price_snapshot_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_invoice_id",
                schema: "finance",
                table: "customer_invoice_lines",
                column: "invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id",
                schema: "finance",
                table: "customer_invoice_lines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_invoice_id_sort_order",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "invoice_id", "sort_order" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_price_snapshot_line_id",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "price_snapshot_line_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id",
                schema: "finance",
                table: "customer_invoices",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_customer_party_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "customer_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_invoice_number",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "invoice_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_payer_party_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "payer_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_price_snapshot_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "price_snapshot_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_reservation_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "reservation_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_schedulable_resource_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "schedulable_resource_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_finance_InboxMessages_ProcessedOn",
                schema: "finance",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_finance_OutboxMessages_ProcessedOn",
                schema: "finance",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_invoice_id",
                schema: "finance",
                table: "payment_allocations",
                column: "invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_payment_id",
                schema: "finance",
                table: "payment_allocations",
                column: "payment_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_tenant_id",
                schema: "finance",
                table: "payment_allocations",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_tenant_id_idempotency_key",
                schema: "finance",
                table: "payment_allocations",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_tenant_id_invoice_id",
                schema: "finance",
                table: "payment_allocations",
                columns: new[] { "tenant_id", "invoice_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocations_tenant_id_payment_id",
                schema: "finance",
                table: "payment_allocations",
                columns: new[] { "tenant_id", "payment_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_recorded_payment_id",
                schema: "finance",
                table: "payment_receipts",
                column: "recorded_payment_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_idempotency_key",
                schema: "finance",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_receipt_number",
                schema: "finance",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "receipt_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_receipts_tenant_id_recorded_payment_id",
                schema: "finance",
                table: "payment_receipts",
                columns: new[] { "tenant_id", "recorded_payment_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_customer_invoice_id",
                schema: "finance",
                table: "payment_refunds",
                column: "customer_invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_recorded_payment_id",
                schema: "finance",
                table: "payment_refunds",
                column: "recorded_payment_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_tenant_id_idempotency_key",
                schema: "finance",
                table: "payment_refunds",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refunds_tenant_id_recorded_payment_id_customer_invo~",
                schema: "finance",
                table: "payment_refunds",
                columns: new[] { "tenant_id", "recorded_payment_id", "customer_invoice_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id",
                schema: "finance",
                table: "recorded_payments",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_idempotency_key",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_payer_party_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "payer_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_payment_number",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "payment_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_reservation_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "reservation_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_schedulable_resource_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "schedulable_resource_id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "customer_invoice_adjustments", schema: "finance");

            migrationBuilder.DropTable(name: "customer_invoice_lines", schema: "finance");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "finance");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "finance");

            migrationBuilder.DropTable(name: "payment_allocations", schema: "finance");

            migrationBuilder.DropTable(name: "payment_receipts", schema: "finance");

            migrationBuilder.DropTable(name: "payment_refunds", schema: "finance");

            migrationBuilder.DropTable(name: "customer_invoices", schema: "finance");

            migrationBuilder.DropTable(name: "recorded_payments", schema: "finance");
        }
    }
}
