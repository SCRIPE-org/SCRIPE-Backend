using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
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
                name: "SchedulableResourceId",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_SchedulableResourceId",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "SchedulableResourceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PriceQuotes_TenantId_SchedulableResourceId",
                table: "PriceQuotes");

            migrationBuilder.DropColumn(
                name: "SchedulableResourceId",
                table: "PriceQuotes");
        }
    }
}
