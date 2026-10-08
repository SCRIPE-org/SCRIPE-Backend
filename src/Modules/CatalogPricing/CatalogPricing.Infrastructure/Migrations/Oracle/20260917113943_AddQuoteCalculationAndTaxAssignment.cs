using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddQuoteCalculationAndTaxAssignment type.
    /// </summary>
    public partial class AddQuoteCalculationAndTaxAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CALCULATION_IDEMPOTENCY_KEY",
                table: "PRICE_QUOTES",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TAX_CATEGORY_ID",
                table: "OFFERINGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_CALCULATION_IDEMPOTENCY_KEY",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "CALCULATION_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"CALCULATION_IDEMPOTENCY_KEY\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TAX_CATEGORY_ID",
                table: "OFFERINGS",
                column: "TAX_CATEGORY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_TAX_CATEGORY_ID",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "TAX_CATEGORY_ID" });

            migrationBuilder.AddForeignKey(
                name: "FK_OFFERINGS_TAX_CATEGORIES_TAX_CATEGORY_ID",
                table: "OFFERINGS",
                column: "TAX_CATEGORY_ID",
                principalTable: "TAX_CATEGORIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OFFERINGS_TAX_CATEGORIES_TAX_CATEGORY_ID",
                table: "OFFERINGS");

            migrationBuilder.DropIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_CALCULATION_IDEMPOTENCY_KEY",
                table: "PRICE_QUOTES");

            migrationBuilder.DropIndex(
                name: "IX_OFFERINGS_TAX_CATEGORY_ID",
                table: "OFFERINGS");

            migrationBuilder.DropIndex(
                name: "IX_OFFERINGS_TENANT_ID_TAX_CATEGORY_ID",
                table: "OFFERINGS");

            migrationBuilder.DropColumn(
                name: "CALCULATION_IDEMPOTENCY_KEY",
                table: "PRICE_QUOTES");

            migrationBuilder.DropColumn(
                name: "TAX_CATEGORY_ID",
                table: "OFFERINGS");
        }
    }
}
