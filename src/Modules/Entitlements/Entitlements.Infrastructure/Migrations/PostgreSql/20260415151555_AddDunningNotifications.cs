using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddDunningNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions");

            migrationBuilder.AlterColumn<string>(
                name: "gateway_response",
                table: "PaymentTransactions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "dunning_notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<string>(type: "text", nullable: false),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    sent_to_email = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("PK_dunning_notifications", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true,
                filter: "\"PromoCode\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dunning_notifications");

            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions");

            migrationBuilder.AlterColumn<string>(
                name: "gateway_response",
                table: "PaymentTransactions",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL AND [IsDeleted] = 0");
        }
    }
}
