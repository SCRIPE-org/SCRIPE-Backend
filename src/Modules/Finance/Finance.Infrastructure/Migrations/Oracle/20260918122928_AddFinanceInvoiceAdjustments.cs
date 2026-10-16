using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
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
                name: "ADJUSTMENT_AMOUNT",
                table: "CUSTOMER_INVOICES",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOMER_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUS_PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REPLACEMENT_PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TRANSITION_CODE = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    ADJUSTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ADJUSTED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_CUSTOMER_INVOICE_ADJUSTMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_INVOICE_ADJUSTMENTS_CUSTOMER_INVOICES_CUSTOMER_INVOICE_ID",
                        column: x => x.CUSTOMER_INVOICE_ID,
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_CUSTOMER_INVOICE_ID",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                column: "CUSTOMER_INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_TENANT_ID_CUSTOMER_INVOICE_ID_ADJUSTED_AT_UTC",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_ID", "ADJUSTED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_TENANT_ID_REPLACEMENT_PRICE_SNAPSHOT_ID",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                columns: new[] { "TENANT_ID", "REPLACEMENT_PRICE_SNAPSHOT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS");

            migrationBuilder.DropColumn(
                name: "ADJUSTMENT_AMOUNT",
                table: "CUSTOMER_INVOICES");
        }
    }
}
