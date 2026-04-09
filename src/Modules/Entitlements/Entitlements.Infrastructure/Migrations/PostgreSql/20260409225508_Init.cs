using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Editions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    tier_level = table.Column<int>(type: "integer", nullable: false),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fallback_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    overflow_policy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "Block"),
                    allow_monthly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_yearly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_lifetime = table.Column<bool>(type: "boolean", nullable: false),
                    allow_trial = table.Column<bool>(type: "boolean", nullable: false),
                    trial_duration_days = table.Column<int>(type: "integer", nullable: false),
                    trial_is_free = table.Column<bool>(type: "boolean", nullable: false),
                    trial_discount_percent = table.Column<int>(type: "integer", nullable: false),
                    grace_period_days = table.Column<int>(type: "integer", nullable: false),
                    current_version = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_Editions", x => x.id);
                    table.ForeignKey(
                        name: "FK_Editions_Editions_fallback_edition_id",
                        column: x => x.fallback_edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Features",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    value_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    default_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    module = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_visible_in_u_i = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_Features", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ModuleFeatureDefinitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    module = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    description_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    description_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    default_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_enforceable = table.Column<bool>(type: "boolean", nullable: false),
                    unit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system_defined = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_ModuleFeatureDefinitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformRevenueRecords",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stripe_charge_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    gross_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    platform_fee_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    net_to_tenant = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    transaction_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    commission_percent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    commission_fixed = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    commission_source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRevenueRecords", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedWebhookEvents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    event_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    event_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    processed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    succeeded = table.Column<bool>(type: "boolean", nullable: false),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    raw_payload = table.Column<string>(type: "text", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedWebhookEvents", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    used = table.Column<int>(type: "integer", nullable: false),
                    reserved = table.Column<int>(type: "integer", nullable: false),
                    max = table.Column<int>(type: "integer", nullable: false),
                    pool_root_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pool_max = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_QuotaCounters", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPaymentConfigurations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    stripe_connected_account_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    connected_account_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    onboarding_completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    charges_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    payouts_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    commission_percent = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    commission_fixed = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    payout_schedule = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    statement_descriptor = table.Column<string>(type: "character varying(22)", maxLength: 22, nullable: true),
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
                    table.PrimaryKey("PK_TenantPaymentConfigurations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    payment_mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    stripe_product_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_price_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    trial_days = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlans", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TrialNotifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    sent_to_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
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
                    table.PrimaryKey("PK_TrialNotifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "UsageRecords",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    feature_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    quantity = table.Column<long>(type: "bigint", nullable: false),
                    period_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageRecords", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "UserPlanOverrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_UserPlanOverrides", x => x.id);
                });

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

            migrationBuilder.CreateTable(
                name: "EditionVersions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    change_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    rollout_strategy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    scheduled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    canary_percentage = table.Column<int>(type: "integer", nullable: true),
                    feature_values_json = table.Column<string>(type: "text", nullable: false),
                    pricing_snapshot_json = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    canceled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_EditionVersions", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionVersions_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trial_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    grace_period_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expiry_behavior = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    downgraded_from_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    downgraded_from_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    downgraded_from_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    downgraded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    suspension_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    base_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    adjustment_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount_usd = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    exchange_rate_to_usd = table.Column<decimal>(type: "numeric(18,6)", nullable: false),
                    applied_promotion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    applied_promo_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    applied_promotion_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    promotion_discount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    promotion_expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refund_type = table.Column<int>(type: "integer", nullable: false),
                    refund_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refund_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    stripe_customer_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_subscription_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_invoice_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_product_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_price_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    dunning_attempt = table.Column<int>(type: "integer", nullable: false),
                    last_payment_attempt_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    next_retry_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_payment_failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    current_period_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    current_period_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_downgraded_from_edition_id",
                        column: x => x.downgraded_from_edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EditionFeatures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionFeatures", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Features_feature_id",
                        column: x => x.feature_id,
                        principalTable: "Features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureOverrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureOverrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantFeatureOverrides_Features_feature_id",
                        column: x => x.feature_id,
                        principalTable: "Features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanFeatures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_included = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanFeatures", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trial_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    stripe_customer_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_subscription_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    assigned_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    dunning_attempt = table.Column<int>(type: "integer", nullable: false),
                    current_period_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    current_period_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_UserSubscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    invoice_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    issue_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    due_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    scope = table.Column<int>(type: "integer", nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    tax_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    platform_fee = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    stripe_invoice_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    stripe_hosted_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    stripe_invoice_url = table.Column<string>(type: "text", nullable: true),
                    stripe_pdf_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    stripe_invoice_pdf = table.Column<string>(type: "text", nullable: true),
                    branded_pdf_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    company_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    company_address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    vat_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    tax_registration_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.id);
                    table.ForeignKey(
                        name: "FK_Invoices_TenantSubscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "trial_snapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_count = table.Column<int>(type: "integer", nullable: false),
                    role_count = table.Column<int>(type: "integer", nullable: false),
                    sub_tenant_count = table.Column<int>(type: "integer", nullable: false),
                    user_group_count = table.Column<int>(type: "integer", nullable: false),
                    captured_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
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
                    table.PrimaryKey("PK_trial_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "FK_trial_snapshots_TenantSubscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "TenantSubscriptions",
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

            migrationBuilder.CreateTable(
                name: "InvoiceLineItems",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    tax_rate = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    tax_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    tax_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    line_total = table.Column<decimal>(type: "numeric", nullable: false),
                    edition_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    plan_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLineItems", x => x.id);
                    table.ForeignKey(
                        name: "FK_InvoiceLineItems_Invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_edition_id",
                table: "EditionFeatures",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_edition_id_feature_id",
                table: "EditionFeatures",
                columns: new[] { "edition_id", "feature_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_feature_id",
                table: "EditionFeatures",
                column: "feature_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_is_deleted",
                table: "EditionFeatures",
                column: "is_deleted");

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

            migrationBuilder.CreateIndex(
                name: "IX_Editions_created_by_tenant_id",
                table: "Editions",
                column: "created_by_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_fallback_edition_id",
                table: "Editions",
                column: "fallback_edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_is_deleted",
                table: "Editions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_is_retired",
                table: "Editions",
                column: "is_retired");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_name",
                table: "Editions",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_edition_id_version_number",
                table: "EditionVersions",
                columns: new[] { "edition_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_is_deleted",
                table: "EditionVersions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_status",
                table: "EditionVersions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_Features_is_deleted",
                table: "Features",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_Features_module",
                table: "Features",
                column: "module");

            migrationBuilder.CreateIndex(
                name: "IX_Features_name",
                table: "Features",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_invoice_id",
                table: "InvoiceLineItems",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_invoice_number",
                table: "Invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_status",
                table: "Invoices",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_stripe_invoice_id",
                table: "Invoices",
                column: "stripe_invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_subscription_id",
                table: "Invoices",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_tenant_id",
                table: "Invoices",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_tenant_id_invoice_date",
                table: "Invoices",
                columns: new[] { "tenant_id", "invoice_date" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleFeatureDefinitions_key",
                table: "ModuleFeatureDefinitions",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleFeatureDefinitions_module",
                table: "ModuleFeatureDefinitions",
                column: "module");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_is_deleted",
                table: "OverrideCostAdjustments",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_stripe_charge_id",
                table: "PlatformRevenueRecords",
                column: "stripe_charge_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_tenant_id",
                table: "PlatformRevenueRecords",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_tenant_id_transaction_date",
                table: "PlatformRevenueRecords",
                columns: new[] { "tenant_id", "transaction_date" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_transaction_date",
                table: "PlatformRevenueRecords",
                column: "transaction_date");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedWebhookEvents_processed_at",
                table: "ProcessedWebhookEvents",
                column: "processed_at");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedWebhookEvents_provider_event_id",
                table: "ProcessedWebhookEvents",
                columns: new[] { "provider", "event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_is_deleted",
                table: "QuotaCounters",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id",
                table: "QuotaCounters",
                column: "pool_root_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id_resource_type_is_deleted",
                table: "QuotaCounters",
                columns: new[] { "pool_root_tenant_id", "resource_type", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_tenant_id",
                table: "QuotaCounters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_tenant_id_resource_type",
                table: "QuotaCounters",
                columns: new[] { "tenant_id", "resource_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_feature_id",
                table: "TenantFeatureOverrides",
                column: "feature_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_is_deleted",
                table: "TenantFeatureOverrides",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id",
                table: "TenantFeatureOverrides",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfigurations_stripe_connected_account_id",
                table: "TenantPaymentConfigurations",
                column: "stripe_connected_account_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfigurations_tenant_id",
                table: "TenantPaymentConfigurations",
                column: "tenant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id",
                table: "TenantPlanFeatures",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_feature_key",
                table: "TenantPlanFeatures",
                columns: new[] { "tenant_plan_id", "feature_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id",
                table: "TenantPlans",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_is_active",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_is_default",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "is_default" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                column: "downgraded_from_edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_edition_id",
                table: "TenantSubscriptions",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_grace_period_ends_at",
                table: "TenantSubscriptions",
                column: "grace_period_ends_at");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_is_deleted",
                table: "TenantSubscriptions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_tenant_id",
                table: "TenantSubscriptions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_tenant_id_type_status",
                table: "TenantSubscriptions",
                columns: new[] { "tenant_id", "type", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_trial_ends_at",
                table: "TenantSubscriptions",
                column: "trial_ends_at");

            migrationBuilder.CreateIndex(
                name: "IX_trial_snapshots_subscription_id",
                table: "trial_snapshots",
                column: "subscription_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_is_deleted",
                table: "TrialNotifications",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_subscription_id_stage",
                table: "TrialNotifications",
                columns: new[] { "subscription_id", "stage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_tenant_id",
                table: "TrialNotifications",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_recorded_at",
                table: "UsageRecords",
                column: "recorded_at");

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_tenant_id_feature_key_period_start",
                table: "UsageRecords",
                columns: new[] { "tenant_id", "feature_key", "period_start" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_tenant_id_user_id_feature_key_period_start",
                table: "UsageRecords",
                columns: new[] { "tenant_id", "user_id", "feature_key", "period_start" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_expires_at",
                table: "UserPlanOverrides",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_user_id_tenant_id",
                table: "UserPlanOverrides",
                columns: new[] { "user_id", "tenant_id" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_user_id_tenant_id_feature_key",
                table: "UserPlanOverrides",
                columns: new[] { "user_id", "tenant_id", "feature_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_stripe_subscription_id",
                table: "UserSubscriptions",
                column: "stripe_subscription_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_id",
                table: "UserSubscriptions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_id_tenant_plan_id_status",
                table: "UserSubscriptions",
                columns: new[] { "tenant_id", "tenant_plan_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_plan_id",
                table: "UserSubscriptions",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_user_id_tenant_id",
                table: "UserSubscriptions",
                columns: new[] { "user_id", "tenant_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionFeatures");

            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "ModuleFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropTable(
                name: "PlatformRevenueRecords");

            migrationBuilder.DropTable(
                name: "ProcessedWebhookEvents");

            migrationBuilder.DropTable(
                name: "QuotaCounters");

            migrationBuilder.DropTable(
                name: "TenantPaymentConfigurations");

            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "trial_snapshots");

            migrationBuilder.DropTable(
                name: "TrialNotifications");

            migrationBuilder.DropTable(
                name: "UsageRecords");

            migrationBuilder.DropTable(
                name: "UserPlanOverrides");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "TenantPlans");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "Features");

            migrationBuilder.DropTable(
                name: "Editions");
        }
    }
}
