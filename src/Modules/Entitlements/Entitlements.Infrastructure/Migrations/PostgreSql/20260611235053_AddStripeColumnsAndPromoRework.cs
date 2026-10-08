using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddStripeColumnsAndPromoRework type.
    /// </summary>
    public partial class AddStripeColumnsAndPromoRework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "stripe_product_id",
                table: "Editions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "duration_months",
                table: "EditionPromotions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "duration_type",
                table: "EditionPromotions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_synced_at",
                table: "EditionPromotions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "stripe_coupon_id",
                table: "EditionPromotions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "stripe_promotion_code_id",
                table: "EditionPromotions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sync_error",
                table: "EditionPromotions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sync_status",
                table: "EditionPromotions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "stripe_price_id",
                table: "EditionPrices",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperationalAlerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    severity = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    recommended_action = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    payload_json = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolved_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationalAlerts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "PromotionRedemptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    redeemed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionRedemptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PromotionRedemptions_EditionPromotions_promotion_id",
                        column: x => x.promotion_id,
                        principalTable: "EditionPromotions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_stripe_coupon_id",
                table: "EditionPromotions",
                column: "stripe_coupon_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_sync_status",
                table: "EditionPromotions",
                column: "sync_status");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_created_at",
                table: "OperationalAlerts",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_severity",
                table: "OperationalAlerts",
                column: "severity");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_status",
                table: "OperationalAlerts",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_type",
                table: "OperationalAlerts",
                column: "type");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_promotion_id",
                table: "PromotionRedemptions",
                column: "promotion_id");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_promotion_id_email_hash",
                table: "PromotionRedemptions",
                columns: new[] { "promotion_id", "email_hash" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_redeemed_at",
                table: "PromotionRedemptions",
                column: "redeemed_at");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_tenant_id",
                table: "PromotionRedemptions",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationalAlerts");

            migrationBuilder.DropTable(
                name: "PromotionRedemptions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_stripe_coupon_id",
                table: "EditionPromotions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_sync_status",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "stripe_product_id",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "duration_months",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "duration_type",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "last_synced_at",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "stripe_coupon_id",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "stripe_promotion_code_id",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "sync_error",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "sync_status",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "stripe_price_id",
                table: "EditionPrices");
        }
    }
}
