using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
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
                name: "schedulable_resource_id",
                table: "price_quotes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_schedulable_resource_id",
                table: "price_quotes",
                columns: new[] { "tenant_id", "schedulable_resource_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_price_quotes_tenant_id_schedulable_resource_id",
                table: "price_quotes");

            migrationBuilder.DropColumn(
                name: "schedulable_resource_id",
                table: "price_quotes");
        }
    }
}
