using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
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
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                table: "CUSTOMER_INVOICES");

            migrationBuilder.CreateTable(
                name: "PAYMENT_RECEIPTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECEIPT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    ISSUED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISSUED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACKNOWLEDGEMENT_NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_PAYMENT_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_RECEIPTS_RECORDED_PAYMENTS_RECORDED_PAYMENT_ID",
                        column: x => x.RECORDED_PAYMENT_ID,
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_REFUNDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REFUNDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REFUNDED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXTERNAL_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_PAYMENT_REFUNDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUNDS_CUSTOMER_INVOICES_CUSTOMER_INVOICE_ID",
                        column: x => x.CUSTOMER_INVOICE_ID,
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUNDS_RECORDED_PAYMENTS_RECORDED_PAYMENT_ID",
                        column: x => x.RECORDED_PAYMENT_ID,
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"RESERVATION_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_RECORDED_PAYMENT_ID",
                table: "PAYMENT_RECEIPTS",
                column: "RECORDED_PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_RECEIPT_NUMBER",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "RECEIPT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_RECORDED_PAYMENT_ID",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "RECORDED_PAYMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_CUSTOMER_INVOICE_ID",
                table: "PAYMENT_REFUNDS",
                column: "CUSTOMER_INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_RECORDED_PAYMENT_ID",
                table: "PAYMENT_REFUNDS",
                column: "RECORDED_PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "PAYMENT_REFUNDS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_TENANT_ID_RECORDED_PAYMENT_ID_CUSTOMER_INVOICE_ID",
                table: "PAYMENT_REFUNDS",
                columns: new[] { "TENANT_ID", "RECORDED_PAYMENT_ID", "CUSTOMER_INVOICE_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PAYMENT_RECEIPTS");

            migrationBuilder.DropTable(
                name: "PAYMENT_REFUNDS");

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                table: "CUSTOMER_INVOICES");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" });
        }
    }
}
