using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPricingAndCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "adjustment_amount",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "base_amount",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "TenantSubscriptions",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "exchange_rate_to_usd",
                table: "TenantSubscriptions",
                type: "numeric(18,6)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_amount",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_amount_usd",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "EditionPrices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionPrices", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionPrices_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OverrideCostAdjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    override_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_usd = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OverrideCostAdjustments", x => x.id);
                    table.ForeignKey(
                        name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_override_id",
                        column: x => x.override_id,
                        principalTable: "TenantFeatureOverrides",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_edition_id",
                table: "EditionPrices",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_edition_id_currency_billing_cycle",
                table: "EditionPrices",
                columns: new[] { "edition_id", "currency", "billing_cycle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_is_deleted",
                table: "EditionPrices",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_is_deleted",
                table: "OverrideCostAdjustments",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropColumn(
                name: "adjustment_amount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "base_amount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "exchange_rate_to_usd",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "total_amount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "total_amount_usd",
                table: "TenantSubscriptions");
        }
    }
}
