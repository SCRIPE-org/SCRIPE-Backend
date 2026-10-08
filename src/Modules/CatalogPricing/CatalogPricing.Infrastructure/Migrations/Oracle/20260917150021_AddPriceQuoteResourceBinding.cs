using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPriceQuoteResourceBinding type.
    /// </summary>
    public partial class AddPriceQuoteResourceBinding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SCHEDULABLE_RESOURCE_ID",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                table: "PRICE_QUOTES");

            migrationBuilder.DropColumn(
                name: "SCHEDULABLE_RESOURCE_ID",
                table: "PRICE_QUOTES");
        }
    }
}
