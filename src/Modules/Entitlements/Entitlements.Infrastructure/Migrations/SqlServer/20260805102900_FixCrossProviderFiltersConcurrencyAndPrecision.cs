using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the FixCrossProviderFiltersConcurrencyAndPrecision type.
    /// </summary>
    public partial class FixCrossProviderFiltersConcurrencyAndPrecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GatewayPriceMappings_EditionPriceId_Gateway",
                table: "GatewayPriceMappings");

            migrationBuilder.AddColumn<Guid>(
                name: "ConcurrencyStamp",
                table: "CommissionInvoices",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                table: "CommissionChargeAttempts",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,3)",
                oldPrecision: 18,
                oldScale: 3);

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_EditionPriceId_Gateway",
                table: "GatewayPriceMappings",
                columns: new[] { "EditionPriceId", "Gateway" },
                unique: true,
                filter: "\"IsActive\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GatewayPriceMappings_EditionPriceId_Gateway",
                table: "GatewayPriceMappings");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "CommissionInvoices");

            migrationBuilder.AlterColumn<decimal>(
                name: "Amount",
                table: "CommissionChargeAttempts",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_EditionPriceId_Gateway",
                table: "GatewayPriceMappings",
                columns: new[] { "EditionPriceId", "Gateway" },
                unique: true,
                filter: "[IsActive] = 1");
        }
    }
}
