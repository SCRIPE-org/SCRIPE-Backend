using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPriceSnapshots type.
    /// </summary>
    public partial class AddPriceSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PRICE_SNAPSHOTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUESTED_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REQUESTED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ROUNDING_ADJUSTMENT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    GRAND_TOTAL = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CAPTURE_IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CAPTURED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    BOUND_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    BOUND_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_PRICE_SNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_SNAPSHOTS_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_SNAPSHOT_LINES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PRICE_SNAPSHOT_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_SNAPSHOT_LINES_PRICE_SNAPSHOTS_PRICE_SNAPSHOT_ID",
                        column: x => x.PRICE_SNAPSHOT_ID,
                        principalTable: "PRICE_SNAPSHOTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOT_LINES_PRICE_SNAPSHOT_ID_SORT_ORDER",
                table: "PRICE_SNAPSHOT_LINES",
                columns: new[] { "PRICE_SNAPSHOT_ID", "SORT_ORDER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOT_LINES_TENANT_ID",
                table: "PRICE_SNAPSHOT_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_PRICE_QUOTE_ID",
                table: "PRICE_SNAPSHOTS",
                column: "PRICE_QUOTE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID",
                table: "PRICE_SNAPSHOTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_CAPTURE_IDEMPOTENCY_KEY",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "CAPTURE_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_RESERVATION_ID_STATUS",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "RESERVATION_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_RESOURCE_ID",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PRICE_SNAPSHOT_LINES");

            migrationBuilder.DropTable(
                name: "PRICE_SNAPSHOTS");
        }
    }
}
