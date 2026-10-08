using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddResourceRentalPriceConfiguration type.
    /// </summary>
    public partial class AddResourceRentalPriceConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PriceBookId",
                table: "ResourceRentalOfferings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "ResourceRentalOfferings",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "ConfigurationIdempotencyKey",
                table: "PriceBookVersions",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_PriceBookId",
                table: "ResourceRentalOfferings",
                column: "PriceBookId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceRentalOfferings_TenantId_PriceBookId",
                table: "ResourceRentalOfferings",
                columns: new[] { "TenantId", "PriceBookId" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceBookVersions_TenantId_ConfigurationIdempotencyKey",
                table: "PriceBookVersions",
                columns: new[] { "TenantId", "ConfigurationIdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [ConfigurationIdempotencyKey] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ResourceRentalOfferings_PriceBooks_PriceBookId",
                table: "ResourceRentalOfferings",
                column: "PriceBookId",
                principalTable: "PriceBooks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ResourceRentalOfferings_PriceBooks_PriceBookId",
                table: "ResourceRentalOfferings");

            migrationBuilder.DropIndex(
                name: "IX_ResourceRentalOfferings_PriceBookId",
                table: "ResourceRentalOfferings");

            migrationBuilder.DropIndex(
                name: "IX_ResourceRentalOfferings_TenantId_PriceBookId",
                table: "ResourceRentalOfferings");

            migrationBuilder.DropIndex(
                name: "IX_PriceBookVersions_TenantId_ConfigurationIdempotencyKey",
                table: "PriceBookVersions");

            migrationBuilder.DropColumn(
                name: "PriceBookId",
                table: "ResourceRentalOfferings");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "ResourceRentalOfferings");

            migrationBuilder.DropColumn(
                name: "ConfigurationIdempotencyKey",
                table: "PriceBookVersions");
        }
    }
}
