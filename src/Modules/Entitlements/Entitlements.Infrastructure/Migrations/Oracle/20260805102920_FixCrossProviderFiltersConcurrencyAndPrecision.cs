using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                table: "TENANT_PAYMENT_GATEWAYS");

            migrationBuilder.DropIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                table: "GATEWAY_PRICE_MAPPINGS");

            migrationBuilder.AddColumn<Guid>(
                name: "CONCURRENCY_STAMP",
                table: "COMMISSION_INVOICES",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<decimal>(
                name: "AMOUNT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "DECIMAL(18,3)",
                oldPrecision: 18,
                oldScale: 3);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                table: "TENANT_PAYMENT_GATEWAYS",
                columns: new[] { "TENANT_ID", "GATEWAY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                table: "GATEWAY_PRICE_MAPPINGS",
                columns: new[] { "EDITION_PRICE_ID", "GATEWAY" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                table: "TENANT_PAYMENT_GATEWAYS");

            migrationBuilder.DropIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                table: "GATEWAY_PRICE_MAPPINGS");

            migrationBuilder.DropColumn(
                name: "CONCURRENCY_STAMP",
                table: "COMMISSION_INVOICES");

            migrationBuilder.AlterColumn<decimal>(
                name: "AMOUNT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                type: "DECIMAL(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "DECIMAL(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                table: "TENANT_PAYMENT_GATEWAYS",
                columns: new[] { "TENANT_ID", "GATEWAY" },
                unique: true,
                filter: "\"IsDeleted\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                table: "GATEWAY_PRICE_MAPPINGS",
                columns: new[] { "EDITION_PRICE_ID", "GATEWAY" },
                unique: true,
                filter: "[IsActive] = 1");
        }
    }
}
