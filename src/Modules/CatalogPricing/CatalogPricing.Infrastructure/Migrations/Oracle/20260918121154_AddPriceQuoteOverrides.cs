using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPriceQuoteOverrides type.
    /// </summary>
    public partial class AddPriceQuoteOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PRICE_QUOTE_OVERRIDES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ORIGINAL_GRAND_TOTAL = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ADJUSTMENT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    OVERRIDDEN_GRAND_TOTAL = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_PRICE_QUOTE_OVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTE_OVERRIDES_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_PRICE_QUOTE_ID",
                table: "PRICE_QUOTE_OVERRIDES",
                column: "PRICE_QUOTE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID",
                table: "PRICE_QUOTE_OVERRIDES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID_IDEMPOTENCY_KEY",
                table: "PRICE_QUOTE_OVERRIDES",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID_PRICE_QUOTE_ID",
                table: "PRICE_QUOTE_OVERRIDES",
                columns: new[] { "TENANT_ID", "PRICE_QUOTE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PRICE_QUOTE_OVERRIDES");
        }
    }
}
