using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddFinanceScopeProvenanceAndLineSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "ALLOCATED_AMOUNT",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "REFUNDED_AMOUNT",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m
            );

            migrationBuilder.AddColumn<int>(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "PAYMENT_ALLOCATION_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_ALLOCATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SCOPE_LEVEL = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 0
                    ),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_ALLOCATION_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATION_LINES_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICE_LINE_ID",
                        column: x => x.CUSTOMER_INVOICE_LINE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICE_LINES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATION_LINES_PAYMENT_ALLOCATIONS_PAYMENT_ALLOCATION_ID",
                        column: x => x.PAYMENT_ALLOCATION_ID,
                        principalSchema: "FINANCE",
                        principalTable: "PAYMENT_ALLOCATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYMENT_REFUND_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_REFUND_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SCOPE_LEVEL = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 0
                    ),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_REFUND_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUND_LINES_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICE_LINE_ID",
                        column: x => x.CUSTOMER_INVOICE_LINE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICE_LINES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUND_LINES_PAYMENT_REFUNDS_PAYMENT_REFUND_ID",
                        column: x => x.PAYMENT_REFUND_ID,
                        principalSchema: "FINANCE",
                        principalTable: "PAYMENT_REFUNDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SITE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SITE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "SITE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "CUSTOMER_INVOICE_LINE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_PAYMENT_ALLOCATION_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "PAYMENT_ALLOCATION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_LINE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_PAYMENT_ALLOCATION_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "PAYMENT_ALLOCATION_ID", "CUSTOMER_INVOICE_LINE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "CUSTOMER_INVOICE_LINE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_PAYMENT_REFUND_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "PAYMENT_REFUND_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_LINE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_PAYMENT_REFUND_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "PAYMENT_REFUND_ID", "CUSTOMER_INVOICE_LINE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PAYMENT_ALLOCATION_LINES", schema: "FINANCE");

            migrationBuilder.DropTable(name: "PAYMENT_REFUND_LINES", schema: "FINANCE");

            migrationBuilder.DropIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );

            migrationBuilder.DropColumn(
                name: "ALLOCATED_AMOUNT",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "REFUNDED_AMOUNT",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "SCOPE_LEVEL",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES"
            );
        }
    }
}
