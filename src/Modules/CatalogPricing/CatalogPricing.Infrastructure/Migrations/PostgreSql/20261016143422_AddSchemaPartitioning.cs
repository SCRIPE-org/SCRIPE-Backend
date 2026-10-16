using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "tax_categories",
                newName: "tax_categories",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "resource_rental_offerings",
                newName: "resource_rental_offerings",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "pricing_rules",
                newName: "pricing_rules",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_snapshots",
                newName: "price_snapshots",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_snapshot_lines",
                newName: "price_snapshot_lines",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_quotes",
                newName: "price_quotes",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_quote_overrides",
                newName: "price_quote_overrides",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_quote_lines",
                newName: "price_quote_lines",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_entries",
                newName: "price_entries",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_books",
                newName: "price_books",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "price_book_versions",
                newName: "price_book_versions",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "offerings",
                newName: "offerings",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "discount_rules",
                newName: "discount_rules",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "customer_agreement_rates",
                newName: "customer_agreement_rates",
                newSchema: "catalogpricing");

            migrationBuilder.RenameTable(
                name: "catalog_items",
                newName: "catalog_items",
                newSchema: "catalogpricing");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "tax_categories",
                schema: "catalogpricing",
                newName: "tax_categories");

            migrationBuilder.RenameTable(
                name: "resource_rental_offerings",
                schema: "catalogpricing",
                newName: "resource_rental_offerings");

            migrationBuilder.RenameTable(
                name: "pricing_rules",
                schema: "catalogpricing",
                newName: "pricing_rules");

            migrationBuilder.RenameTable(
                name: "price_snapshots",
                schema: "catalogpricing",
                newName: "price_snapshots");

            migrationBuilder.RenameTable(
                name: "price_snapshot_lines",
                schema: "catalogpricing",
                newName: "price_snapshot_lines");

            migrationBuilder.RenameTable(
                name: "price_quotes",
                schema: "catalogpricing",
                newName: "price_quotes");

            migrationBuilder.RenameTable(
                name: "price_quote_overrides",
                schema: "catalogpricing",
                newName: "price_quote_overrides");

            migrationBuilder.RenameTable(
                name: "price_quote_lines",
                schema: "catalogpricing",
                newName: "price_quote_lines");

            migrationBuilder.RenameTable(
                name: "price_entries",
                schema: "catalogpricing",
                newName: "price_entries");

            migrationBuilder.RenameTable(
                name: "price_books",
                schema: "catalogpricing",
                newName: "price_books");

            migrationBuilder.RenameTable(
                name: "price_book_versions",
                schema: "catalogpricing",
                newName: "price_book_versions");

            migrationBuilder.RenameTable(
                name: "offerings",
                schema: "catalogpricing",
                newName: "offerings");

            migrationBuilder.RenameTable(
                name: "discount_rules",
                schema: "catalogpricing",
                newName: "discount_rules");

            migrationBuilder.RenameTable(
                name: "customer_agreement_rates",
                schema: "catalogpricing",
                newName: "customer_agreement_rates");

            migrationBuilder.RenameTable(
                name: "catalog_items",
                schema: "catalogpricing",
                newName: "catalog_items");
        }
    }
}
