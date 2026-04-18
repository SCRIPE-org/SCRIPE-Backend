using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class ElevateTierTwoFull : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_key",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "price",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "display_name",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "key",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "value_type",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "billing_cycle",
                table: "TenantPlans",
                newName: "status");

            migrationBuilder.AddColumn<decimal>(
                name: "discount_amount",
                table: "UserSubscriptions",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "external_payment_id",
                table: "UserSubscriptions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "grace_period_ends_at",
                table: "UserSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_self_service",
                table: "UserSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "original_price",
                table: "UserSubscriptions",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_method",
                table: "UserSubscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "promotion_code",
                table: "UserSubscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "promotion_id",
                table: "UserSubscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "suspended_at",
                table: "UserSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tenant_plan_version_number",
                table: "UserSubscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "description",
                table: "TenantPlans",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "allow_lifetime",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_monthly",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_trial",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_yearly",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "badge_text",
                table: "TenantPlans",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "color",
                table: "TenantPlans",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "current_version",
                table: "TenantPlans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "display_name_ar",
                table: "TenantPlans",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name_en",
                table: "TenantPlans",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "fallback_plan_id",
                table: "TenantPlans",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "grace_period_days",
                table: "TenantPlans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "icon_name",
                table: "TenantPlans",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_contact_sales_only",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_retired",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_self_service_enabled",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "max_subscribers",
                table: "TenantPlans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tagline",
                table: "TenantPlans",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tier_level",
                table: "TenantPlans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "trial_discount_percent",
                table: "TenantPlans",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "trial_is_free",
                table: "TenantPlans",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_feature_definition_id",
                table: "TenantPlanFeatures",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "TenantFeatureDefinitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    value_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    default_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureDefinitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPrices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPrices", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPrices_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPromotions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    discount_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    discount_value = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    max_redemptions = table.Column<int>(type: "integer", nullable: true),
                    current_redemptions = table.Column<int>(type: "integer", nullable: false),
                    starts_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    minimum_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    applicable_cycles = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_auto_applied = table.Column<bool>(type: "boolean", nullable: false),
                    is_stackable = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPromotions", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPromotions_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanVersions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    change_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    feature_values_json = table.Column<string>(type: "text", nullable: false),
                    pricing_snapshot_json = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlanVersions", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantPlanVersions_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_promotion_id",
                table: "UserSubscriptions",
                column: "promotion_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_fallback_plan_id",
                table: "TenantPlans",
                column: "fallback_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_status",
                table: "TenantPlans",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_feature_definition_id",
                table: "TenantPlanFeatures",
                column: "tenant_feature_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_tenant_feature_definition~",
                table: "TenantPlanFeatures",
                columns: new[] { "tenant_plan_id", "tenant_feature_definition_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_is_deleted",
                table: "TenantFeatureDefinitions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_tenant_id",
                table: "TenantFeatureDefinitions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_tenant_id_key",
                table: "TenantFeatureDefinitions",
                columns: new[] { "tenant_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_tenant_plan_id",
                table: "TenantPlanPrices",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_tenant_plan_id_currency_billing_cycle",
                table: "TenantPlanPrices",
                columns: new[] { "tenant_plan_id", "currency", "billing_cycle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_is_deleted",
                table: "TenantPlanPromotions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_tenant_id",
                table: "TenantPlanPromotions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_tenant_id_code",
                table: "TenantPlanPromotions",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_tenant_plan_id",
                table: "TenantPlanPromotions",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_is_deleted",
                table: "TenantPlanVersions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_status",
                table: "TenantPlanVersions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_tenant_plan_id",
                table: "TenantPlanVersions",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_tenant_plan_id_version_number",
                table: "TenantPlanVersions",
                columns: new[] { "tenant_plan_id", "version_number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_tenant_feature_~",
                table: "TenantPlanFeatures",
                column: "tenant_feature_definition_id",
                principalTable: "TenantFeatureDefinitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlans_TenantPlans_fallback_plan_id",
                table: "TenantPlans",
                column: "fallback_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_promotion_id",
                table: "UserSubscriptions",
                column: "promotion_id",
                principalTable: "TenantPlanPromotions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_tenant_feature_~",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlans_TenantPlans_fallback_plan_id",
                table: "TenantPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_promotion_id",
                table: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "TenantPlanPrices");

            migrationBuilder.DropTable(
                name: "TenantPlanPromotions");

            migrationBuilder.DropTable(
                name: "TenantPlanVersions");

            migrationBuilder.DropIndex(
                name: "IX_UserSubscriptions_promotion_id",
                table: "UserSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_fallback_plan_id",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_status",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_tenant_feature_definition_id",
                table: "TenantPlanFeatures");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_tenant_feature_definition~",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "discount_amount",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "external_payment_id",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "grace_period_ends_at",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "is_self_service",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "original_price",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "payment_method",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "promotion_code",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "promotion_id",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "suspended_at",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "tenant_plan_version_number",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "allow_lifetime",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "allow_monthly",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "allow_trial",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "allow_yearly",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "badge_text",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "color",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "current_version",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "display_name_ar",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "display_name_en",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "fallback_plan_id",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "grace_period_days",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "icon_name",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "is_contact_sales_only",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "is_retired",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "is_self_service_enabled",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "max_subscribers",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "tagline",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "tier_level",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "trial_discount_percent",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "trial_is_free",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "tenant_feature_definition_id",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "TenantPlans",
                newName: "billing_cycle");

            migrationBuilder.AlterColumn<string>(
                name: "description",
                table: "TenantPlans",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "TenantPlans",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "TenantPlans",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "display_name",
                table: "TenantPlanFeatures",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "key",
                table: "TenantPlanFeatures",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "value_type",
                table: "TenantPlanFeatures",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_key",
                table: "TenantPlanFeatures",
                columns: new[] { "tenant_plan_id", "key" },
                unique: true);
        }
    }
}
