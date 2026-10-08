using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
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
                name: "CalculationIdempotencyKey",
                table: "PriceQuotes",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TaxCategoryId",
                table: "Offerings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_CalculationIdempotencyKey",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "CalculationIdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [CalculationIdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TaxCategoryId",
                table: "Offerings",
                column: "TaxCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_TaxCategoryId",
                table: "Offerings",
                columns: new[] { "TenantId", "TaxCategoryId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Offerings_TaxCategories_TaxCategoryId",
                table: "Offerings",
                column: "TaxCategoryId",
                principalTable: "TaxCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Offerings_TaxCategories_TaxCategoryId",
                table: "Offerings");

            migrationBuilder.DropIndex(
                name: "IX_PriceQuotes_TenantId_CalculationIdempotencyKey",
                table: "PriceQuotes");

            migrationBuilder.DropIndex(
                name: "IX_Offerings_TaxCategoryId",
                table: "Offerings");

            migrationBuilder.DropIndex(
                name: "IX_Offerings_TenantId_TaxCategoryId",
                table: "Offerings");

            migrationBuilder.DropColumn(
                name: "CalculationIdempotencyKey",
                table: "PriceQuotes");

            migrationBuilder.DropColumn(
                name: "TaxCategoryId",
                table: "Offerings");
        }
    }
}
