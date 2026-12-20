using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddFinanceScopeProvenanceAndLineSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "finance",
                table: "recorded_payments",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "finance",
                table: "recorded_payments",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "scope_level",
                schema: "finance",
                table: "recorded_payments",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "finance",
                table: "recorded_payments",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_entity_id",
                schema: "finance",
                table: "recorded_payments",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "source_entity_type_key",
                schema: "finance",
                table: "recorded_payments",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "finance",
                table: "customer_invoices",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "finance",
                table: "customer_invoices",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "scope_level",
                schema: "finance",
                table: "customer_invoices",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "finance",
                table: "customer_invoices",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_entity_id",
                schema: "finance",
                table: "customer_invoices",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "source_entity_type_key",
                schema: "finance",
                table: "customer_invoices",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "allocated_amount",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "facility_resource_profile_id",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "refunded_amount",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<int>(
                name: "scope_level",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_entity_id",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "source_entity_type_key",
                schema: "finance",
                table: "customer_invoice_lines",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "payment_allocation_lines",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_allocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_invoice_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    scope_level = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 0
                    ),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_payment_allocation_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_allocation_lines_customer_invoice_lines_customer_in~",
                        column: x => x.customer_invoice_line_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoice_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_payment_allocation_lines_payment_allocations_payment_alloca~",
                        column: x => x.payment_allocation_id,
                        principalSchema: "finance",
                        principalTable: "payment_allocations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payment_refund_lines",
                schema: "finance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_invoice_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    scope_level = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 0
                    ),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_payment_refund_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_refund_lines_customer_invoice_lines_customer_invoic~",
                        column: x => x.customer_invoice_line_id,
                        principalSchema: "finance",
                        principalTable: "customer_invoice_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_payment_refund_lines_payment_refunds_payment_refund_id",
                        column: x => x.payment_refund_id,
                        principalSchema: "finance",
                        principalTable: "payment_refunds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_branch_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_department_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "department_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_site_id",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "site_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recorded_payments_tenant_id_source_entity_type_key_source_e~",
                schema: "finance",
                table: "recorded_payments",
                columns: new[] { "tenant_id", "source_entity_type_key", "source_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_branch_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_department_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "department_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_site_id",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "site_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_source_entity_type_key_source_e~",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "source_entity_type_key", "source_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_branch_id",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_department_id",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "department_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_facility_resource_profile_~",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "facility_resource_profile_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_site_id",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "site_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_invoice_lines_tenant_id_source_entity_type_key_sou~",
                schema: "finance",
                table: "customer_invoice_lines",
                columns: new[] { "tenant_id", "source_entity_type_key", "source_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_customer_invoice_line_id",
                schema: "finance",
                table: "payment_allocation_lines",
                column: "customer_invoice_line_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_payment_allocation_id",
                schema: "finance",
                table: "payment_allocation_lines",
                column: "payment_allocation_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_tenant_id",
                schema: "finance",
                table: "payment_allocation_lines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_tenant_id_branch_id",
                schema: "finance",
                table: "payment_allocation_lines",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_tenant_id_customer_invoice_line_id",
                schema: "finance",
                table: "payment_allocation_lines",
                columns: new[] { "tenant_id", "customer_invoice_line_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_tenant_id_facility_resource_profil~",
                schema: "finance",
                table: "payment_allocation_lines",
                columns: new[] { "tenant_id", "facility_resource_profile_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_allocation_lines_tenant_id_payment_allocation_id_cu~",
                schema: "finance",
                table: "payment_allocation_lines",
                columns: new[] { "tenant_id", "payment_allocation_id", "customer_invoice_line_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_customer_invoice_line_id",
                schema: "finance",
                table: "payment_refund_lines",
                column: "customer_invoice_line_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_payment_refund_id",
                schema: "finance",
                table: "payment_refund_lines",
                column: "payment_refund_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_tenant_id",
                schema: "finance",
                table: "payment_refund_lines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_tenant_id_branch_id",
                schema: "finance",
                table: "payment_refund_lines",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_tenant_id_customer_invoice_line_id",
                schema: "finance",
                table: "payment_refund_lines",
                columns: new[] { "tenant_id", "customer_invoice_line_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_tenant_id_facility_resource_profile_id",
                schema: "finance",
                table: "payment_refund_lines",
                columns: new[] { "tenant_id", "facility_resource_profile_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_refund_lines_tenant_id_payment_refund_id_customer_i~",
                schema: "finance",
                table: "payment_refund_lines",
                columns: new[] { "tenant_id", "payment_refund_id", "customer_invoice_line_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "payment_allocation_lines", schema: "finance");

            migrationBuilder.DropTable(name: "payment_refund_lines", schema: "finance");

            migrationBuilder.DropIndex(
                name: "IX_recorded_payments_tenant_id_branch_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropIndex(
                name: "IX_recorded_payments_tenant_id_department_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropIndex(
                name: "IX_recorded_payments_tenant_id_site_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropIndex(
                name: "IX_recorded_payments_tenant_id_source_entity_type_key_source_e~",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_branch_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_department_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_site_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_source_entity_type_key_source_e~",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoice_lines_tenant_id_branch_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoice_lines_tenant_id_department_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoice_lines_tenant_id_facility_resource_profile_~",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoice_lines_tenant_id_site_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropIndex(
                name: "IX_customer_invoice_lines_tenant_id_source_entity_type_key_sou~",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "scope_level",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_id",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_type_key",
                schema: "finance",
                table: "recorded_payments"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "scope_level",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_id",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_type_key",
                schema: "finance",
                table: "customer_invoices"
            );

            migrationBuilder.DropColumn(
                name: "allocated_amount",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "facility_resource_profile_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "refunded_amount",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "scope_level",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_id",
                schema: "finance",
                table: "customer_invoice_lines"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_type_key",
                schema: "finance",
                table: "customer_invoice_lines"
            );
        }
    }
}
