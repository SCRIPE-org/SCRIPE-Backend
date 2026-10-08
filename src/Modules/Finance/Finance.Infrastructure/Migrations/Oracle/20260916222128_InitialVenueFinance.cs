using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the InitialVenueFinance type.
    /// </summary>
    public partial class InitialVenueFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CUSTOMER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEDULABLE_RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    PAID_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    ISSUED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DUE_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SOURCE_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_INVOICES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "RECORDED_PAYMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    METHOD = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ALLOCATED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEDULABLE_RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RECORDED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    EXTERNAL_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RECORDED_PAYMENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICE_LINES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    QUANTITY = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    UNIT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PRICE_SNAPSHOT_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_INVOICE_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_ALLOCATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ALLOCATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_ALLOCATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATIONS_CUSTOMER_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATIONS_RECORDED_PAYMENTS_PAYMENT_ID",
                        column: x => x.PAYMENT_ID,
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_INVOICE_ID",
                table: "CUSTOMER_INVOICE_LINES",
                column: "INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID",
                table: "CUSTOMER_INVOICE_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_INVOICE_ID_SORT_ORDER",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "INVOICE_ID", "SORT_ORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_PRICE_SNAPSHOT_LINE_ID",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "PRICE_SNAPSHOT_LINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID",
                table: "CUSTOMER_INVOICES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_CUSTOMER_PARTY_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "CUSTOMER_PARTY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_INVOICE_NUMBER",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "INVOICE_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_PAYER_PARTY_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "PAYER_PARTY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_PRICE_SNAPSHOT_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "PRICE_SNAPSHOT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_INVOICE_ID",
                table: "PAYMENT_ALLOCATIONS",
                column: "INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_PAYMENT_ID",
                table: "PAYMENT_ALLOCATIONS",
                column: "PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID",
                table: "PAYMENT_ALLOCATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_INVOICE_ID",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "INVOICE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_PAYMENT_ID",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "PAYMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID",
                table: "RECORDED_PAYMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_PAYER_PARTY_ID",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "PAYER_PARTY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_PAYMENT_NUMBER",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "PAYMENT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_RESERVATION_ID",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICE_LINES");

            migrationBuilder.DropTable(
                name: "PAYMENT_ALLOCATIONS");

            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICES");

            migrationBuilder.DropTable(
                name: "RECORDED_PAYMENTS");
        }
    }
}
