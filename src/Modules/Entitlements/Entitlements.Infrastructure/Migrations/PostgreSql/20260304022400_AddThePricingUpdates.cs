using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddThePricingUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "applied_promo_code",
                table: "TenantSubscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "applied_promotion_id",
                table: "TenantSubscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "promotion_discount",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "pricing_snapshot_json",
                table: "EditionVersions",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "allow_lifetime",
                table: "Editions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_monthly",
                table: "Editions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_trial",
                table: "Editions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_yearly",
                table: "Editions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "grace_period_days",
                table: "Editions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "trial_discount_percent",
                table: "Editions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "trial_duration_days",
                table: "Editions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "trial_is_free",
                table: "Editions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "EditionPromotions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    discount_value = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    discount_currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    duration_days = table.Column<int>(type: "integer", nullable: false),
                    applicable_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    promo_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requires_code = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    valid_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    max_redemptions = table.Column<int>(type: "integer", nullable: true),
                    current_redemptions = table.Column<int>(type: "integer", nullable: false),
                    first_time_only = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_EditionPromotions", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionPromotions_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id",
                table: "EditionPromotions",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_is_active",
                table: "EditionPromotions",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_is_deleted",
                table: "EditionPromotions",
                column: "is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "applied_promo_code",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "applied_promotion_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "promotion_discount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "pricing_snapshot_json",
                table: "EditionVersions");

            migrationBuilder.DropColumn(
                name: "allow_lifetime",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "allow_monthly",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "allow_trial",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "allow_yearly",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "grace_period_days",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "trial_discount_percent",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "trial_duration_days",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "trial_is_free",
                table: "Editions");
        }
    }
}
