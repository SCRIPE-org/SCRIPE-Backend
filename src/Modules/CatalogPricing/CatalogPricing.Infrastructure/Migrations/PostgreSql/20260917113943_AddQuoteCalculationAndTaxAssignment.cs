using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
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
                name: "calculation_idempotency_key",
                table: "price_quotes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tax_category_id",
                table: "offerings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_calculation_idempotency_key",
                table: "price_quotes",
                columns: new[] { "tenant_id", "calculation_idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tax_category_id",
                table: "offerings",
                column: "tax_category_id");

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id_tax_category_id",
                table: "offerings",
                columns: new[] { "tenant_id", "tax_category_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_offerings_tax_categories_tax_category_id",
                table: "offerings",
                column: "tax_category_id",
                principalTable: "tax_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_offerings_tax_categories_tax_category_id",
                table: "offerings");

            migrationBuilder.DropIndex(
                name: "IX_price_quotes_tenant_id_calculation_idempotency_key",
                table: "price_quotes");

            migrationBuilder.DropIndex(
                name: "IX_offerings_tax_category_id",
                table: "offerings");

            migrationBuilder.DropIndex(
                name: "IX_offerings_tenant_id_tax_category_id",
                table: "offerings");

            migrationBuilder.DropColumn(
                name: "calculation_idempotency_key",
                table: "price_quotes");

            migrationBuilder.DropColumn(
                name: "tax_category_id",
                table: "offerings");
        }
    }
}
