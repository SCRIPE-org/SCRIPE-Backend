using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                table: "tenant_payment_gateways");

            migrationBuilder.DropIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                table: "gateway_price_mappings");

            migrationBuilder.AddColumn<Guid>(
                name: "concurrency_stamp",
                table: "commission_invoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AlterColumn<decimal>(
                name: "amount",
                table: "commission_charge_attempts",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,3)",
                oldPrecision: 18,
                oldScale: 3);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                table: "tenant_payment_gateways",
                columns: new[] { "tenant_id", "gateway" },
                unique: true,
                filter: "\"is_deleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                table: "gateway_price_mappings",
                columns: new[] { "edition_price_id", "gateway" },
                unique: true,
                filter: "\"is_active\" = true");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                table: "tenant_payment_gateways");

            migrationBuilder.DropIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                table: "gateway_price_mappings");

            migrationBuilder.DropColumn(
                name: "concurrency_stamp",
                table: "commission_invoices");

            migrationBuilder.AlterColumn<decimal>(
                name: "amount",
                table: "commission_charge_attempts",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,4)",
                oldPrecision: 18,
                oldScale: 4);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                table: "tenant_payment_gateways",
                columns: new[] { "tenant_id", "gateway" },
                unique: true,
                filter: "\"is_deleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                table: "gateway_price_mappings",
                columns: new[] { "edition_price_id", "gateway" },
                unique: true,
                filter: "\"is_active\" = true");
        }
    }
}
