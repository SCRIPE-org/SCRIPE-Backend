using System;

using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsReportPreferences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cadence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    include_tenant_breakdown = table.Column<bool>(type: "boolean", nullable: false),
                    include_cohort_analysis = table.Column<bool>(type: "boolean", nullable: false),
                    include_health_scores = table.Column<bool>(type: "boolean", nullable: false),
                    include_forecasting = table.Column<bool>(type: "boolean", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    last_sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_AnalyticsReportPreferences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsSnapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    month = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    mrr_start = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_end = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_new = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_expansion = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_contraction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_churn = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_reactivation = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    active_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    new_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    churned_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_conversions = table.Column<int>(type: "integer", nullable: false),
                    total_revenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    arpu = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    admin_login_count = table.Column<int>(type: "integer", nullable: false),
                    user_login_count = table.Column<int>(type: "integer", nullable: false),
                    active_user_count = table.Column<int>(type: "integer", nullable: false),
                    total_user_count = table.Column<int>(type: "integer", nullable: false),
                    api_call_count = table.Column<int>(type: "integer", nullable: false),
                    health_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    previous_health_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    at_risk_notified = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_AnalyticsSnapshots", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "CommissionInvoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    sequence_number = table.Column<int>(type: "integer", nullable: false),
                    period_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    total_commission = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    due_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    charge_gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    charge_gateway_tx_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    auto_charge_attempts = table.Column<int>(type: "integer", nullable: false),
                    last_charge_attempt_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_charge_failure_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    next_retry_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trigger = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_CommissionInvoices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ConnectPlatformSettings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    global_commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    default_payout_delay_days = table.Column<int>(type: "integer", nullable: false),
                    connect_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    commission_invoice_threshold_amount = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    commission_invoice_grace_days = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_ConnectPlatformSettings", x => x.id);
                });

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

            migrationBuilder.CreateTable(
                name: "EditionCategories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_EditionCategories", x => x.id);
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
                    is_marketing_only = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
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
                name: "TenantPaymentGateways",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<int>(type: "integer", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    encrypted_api_key = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    encrypted_secret_key = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    encrypted_webhook_secret = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    merchant_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    display_label = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    is_test_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false),
                    last_verified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_TenantPaymentGateways", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    tagline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    badge_text = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    icon_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    max_subscribers = table.Column<int>(type: "integer", nullable: true),
                    max_users = table.Column<int>(type: "integer", nullable: false),
                    allow_monthly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_yearly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_lifetime = table.Column<bool>(type: "boolean", nullable: false),
                    allow_trial = table.Column<bool>(type: "boolean", nullable: false),
                    is_self_service_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_contact_sales_only = table.Column<bool>(type: "boolean", nullable: false),
                    trial_days = table.Column<int>(type: "integer", nullable: false),
                    trial_is_free = table.Column<bool>(type: "boolean", nullable: false),
                    trial_discount_percent = table.Column<int>(type: "integer", nullable: false),
                    grace_period_days = table.Column<int>(type: "integer", nullable: false),
                    fallback_plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tier_level = table.Column<int>(type: "integer", nullable: false),
                    current_version = table.Column<int>(type: "integer", nullable: false),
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
                    table.ForeignKey(
                        name: "FK_TenantPlans_TenantPlans_fallback_plan_id",
                        column: x => x.fallback_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantStripeAccounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stripe_account_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    account_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    onboarding_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    charges_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    payouts_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    onboarding_completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    disabled_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    default_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: true),
                    payout_delay_days = table.Column<int>(type: "integer", nullable: false),
                    last_payout_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    total_payouts_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_payouts_count = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_TenantStripeAccounts", x => x.id);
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
                name: "CommissionLedgerEntries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commission_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gateway_transaction_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gross_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    commission_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_CommissionLedgerEntries", x => x.id);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invoi~",
                        column: x => x.commission_invoice_id,
                        principalTable: "CommissionInvoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Editions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    tagline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    recommendation_labels = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tier_level = table.Column<int>(type: "integer", nullable: false),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fallback_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    overflow_policy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "Block"),
                    allow_monthly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_yearly = table.Column<bool>(type: "boolean", nullable: false),
                    allow_lifetime = table.Column<bool>(type: "boolean", nullable: false),
                    allow_trial = table.Column<bool>(type: "boolean", nullable: false),
                    is_self_service_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_contact_sales_only = table.Column<bool>(type: "boolean", nullable: false),
                    trial_duration_days = table.Column<int>(type: "integer", nullable: false),
                    trial_is_free = table.Column<bool>(type: "boolean", nullable: false),
                    trial_discount_percent = table.Column<int>(type: "integer", nullable: false),
                    grace_period_days = table.Column<int>(type: "integer", nullable: false),
                    max_active_subscriptions = table.Column<int>(type: "integer", nullable: false, defaultValue: -1),
                    connect_commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: true),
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
                        name: "FK_Editions_EditionCategories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalTable: "EditionCategories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Editions_Editions_fallback_edition_id",
                        column: x => x.fallback_edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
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
                    tenant_feature_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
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
                        name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_tenant_feature_~",
                        column: x => x.tenant_feature_definition_id,
                        principalTable: "TenantFeatureDefinitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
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

            migrationBuilder.CreateTable(
                name: "EditionFeatures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    display_label_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    display_label_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_highlight = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    highlight_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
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
                    payment_gateway = table.Column<int>(type: "integer", nullable: false),
                    gateway_customer_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gateway_subscription_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    promotion_expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refund_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    refund_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refund_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                name: "UserSubscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trial_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_auto_renew = table.Column<bool>(type: "boolean", nullable: false),
                    external_ref = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    tenant_plan_version_number = table.Column<int>(type: "integer", nullable: true),
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    promotion_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    original_price = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    payment_method = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    external_payment_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    grace_period_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    suspended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_self_service = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSubscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlanPromotions_promotion_id",
                        column: x => x.promotion_id,
                        principalTable: "TenantPlanPromotions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GatewayPriceMappings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_price_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gateway_product_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gateway_plan_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    gateway_metadata = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_verified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_GatewayPriceMappings", x => x.id);
                    table.ForeignKey(
                        name: "FK_GatewayPriceMappings_EditionPrices_edition_price_id",
                        column: x => x.edition_price_id,
                        principalTable: "EditionPrices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sequence_number = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    sub_total = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    discount_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    tax_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    due_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    stripe_invoice_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    pdf_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                        onDelete: ReferentialAction.Restrict);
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
                name: "PlatformCommissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_stripe_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    stripe_transfer_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    stripe_charge_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gross_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    commission_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    net_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    collected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refunded_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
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
                    table.PrimaryKey("PK_PlatformCommissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_TenantStripeAccounts_tenant_stripe_acco~",
                        column: x => x.tenant_stripe_account_id,
                        principalTable: "TenantStripeAccounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_UserSubscriptions_user_subscription_id",
                        column: x => x.user_subscription_id,
                        principalTable: "UserSubscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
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
                    total = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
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
                    table.PrimaryKey("PK_InvoiceLineItems", x => x.id);
                    table.ForeignKey(
                        name: "FK_InvoiceLineItems_Invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    gateway_transaction_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gateway_customer_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    gateway_response = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    processed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_PaymentTransactions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "Invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_admin_id",
                table: "AnalyticsReportPreferences",
                column: "admin_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_cadence",
                table: "AnalyticsReportPreferences",
                column: "cadence");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_is_deleted",
                table: "AnalyticsReportPreferences",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_health_score",
                table: "AnalyticsSnapshots",
                column: "health_score");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_is_deleted",
                table: "AnalyticsSnapshots",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_month",
                table: "AnalyticsSnapshots",
                column: "month");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_tenant_id",
                table: "AnalyticsSnapshots",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_tenant_id_month",
                table: "AnalyticsSnapshots",
                columns: new[] { "tenant_id", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_invoice_number",
                table: "CommissionInvoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_status_next_retry_at",
                table: "CommissionInvoices",
                columns: new[] { "status", "next_retry_at" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_tenant_id_status",
                table: "CommissionInvoices",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_gateway_transaction_id",
                table: "CommissionLedgerEntries",
                column: "gateway_transaction_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_status",
                table: "CommissionLedgerEntries",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_tenant_id_status",
                table: "CommissionLedgerEntries",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectPlatformSettings_is_deleted",
                table: "ConnectPlatformSettings",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_is_deleted",
                table: "EditionCategories",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_name",
                table: "EditionCategories",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_sort_order",
                table: "EditionCategories",
                column: "sort_order");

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
                unique: true);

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
                name: "IX_Editions_edition_category_id",
                table: "Editions",
                column: "edition_category_id");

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
                name: "IX_Features_category",
                table: "Features",
                column: "category");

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
                name: "IX_GatewayPriceMappings_edition_price_id_gateway",
                table: "GatewayPriceMappings",
                columns: new[] { "edition_price_id", "gateway" },
                unique: true,
                filter: "\"is_active\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_gateway_plan_id",
                table: "GatewayPriceMappings",
                column: "gateway_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_gateway_product_id",
                table: "GatewayPriceMappings",
                column: "gateway_product_id");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_invoice_id",
                table: "InvoiceLineItems",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_is_deleted",
                table: "InvoiceLineItems",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_invoice_number",
                table: "Invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_is_deleted",
                table: "Invoices",
                column: "is_deleted");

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
                name: "IX_OverrideCostAdjustments_is_deleted",
                table: "OverrideCostAdjustments",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_gateway_transaction_id",
                table: "PaymentTransactions",
                column: "gateway_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_invoice_id",
                table: "PaymentTransactions",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_is_deleted",
                table: "PaymentTransactions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_status",
                table: "PaymentTransactions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_tenant_id",
                table: "PaymentTransactions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_is_deleted",
                table: "PlatformCommissions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_status",
                table: "PlatformCommissions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_stripe_payment_intent_id",
                table: "PlatformCommissions",
                column: "stripe_payment_intent_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_id",
                table: "PlatformCommissions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_id_created_at",
                table: "PlatformCommissions",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_stripe_account_id",
                table: "PlatformCommissions",
                column: "tenant_stripe_account_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_user_subscription_id",
                table: "PlatformCommissions",
                column: "user_subscription_id");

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
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentGateways_tenant_id_gateway",
                table: "TenantPaymentGateways",
                columns: new[] { "tenant_id", "gateway" },
                unique: true,
                filter: "\"is_deleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_feature_definition_id",
                table: "TenantPlanFeatures",
                column: "tenant_feature_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id",
                table: "TenantPlanFeatures",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_tenant_feature_definition~",
                table: "TenantPlanFeatures",
                columns: new[] { "tenant_plan_id", "tenant_feature_definition_id" },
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
                name: "IX_TenantPlans_fallback_plan_id",
                table: "TenantPlans",
                column: "fallback_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_active",
                table: "TenantPlans",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_deleted",
                table: "TenantPlans",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_public",
                table: "TenantPlans",
                column: "is_public");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_status",
                table: "TenantPlans",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id",
                table: "TenantPlans",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_name",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_sort_order",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "sort_order" });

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

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_is_deleted",
                table: "TenantStripeAccounts",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_onboarding_status",
                table: "TenantStripeAccounts",
                column: "onboarding_status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_stripe_account_id",
                table: "TenantStripeAccounts",
                column: "stripe_account_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_tenant_id",
                table: "TenantStripeAccounts",
                column: "tenant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                column: "downgraded_from_edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_edition_id",
                table: "TenantSubscriptions",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_gateway_subscription_id",
                table: "TenantSubscriptions",
                column: "gateway_subscription_id");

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
                name: "IX_UserSubscriptions_expires_at",
                table: "UserSubscriptions",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_is_deleted",
                table: "UserSubscriptions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_promotion_id",
                table: "UserSubscriptions",
                column: "promotion_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_status",
                table: "UserSubscriptions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_id",
                table: "UserSubscriptions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_plan_id",
                table: "UserSubscriptions",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_trial_ends_at",
                table: "UserSubscriptions",
                column: "trial_ends_at");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_user_id",
                table: "UserSubscriptions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_user_id_tenant_id_status",
                table: "UserSubscriptions",
                columns: new[] { "user_id", "tenant_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsReportPreferences");

            migrationBuilder.DropTable(
                name: "AnalyticsSnapshots");

            migrationBuilder.DropTable(
                name: "CommissionLedgerEntries");

            migrationBuilder.DropTable(
                name: "ConnectPlatformSettings");

            migrationBuilder.DropTable(
                name: "dunning_notifications");

            migrationBuilder.DropTable(
                name: "EditionFeatures");

            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropTable(
                name: "GatewayPriceMappings");

            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");

            migrationBuilder.DropTable(
                name: "PlatformCommissions");

            migrationBuilder.DropTable(
                name: "QuotaCounters");

            migrationBuilder.DropTable(
                name: "TenantPaymentGateways");

            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "TenantPlanPrices");

            migrationBuilder.DropTable(
                name: "TenantPlanVersions");

            migrationBuilder.DropTable(
                name: "trial_snapshots");

            migrationBuilder.DropTable(
                name: "TrialNotifications");

            migrationBuilder.DropTable(
                name: "CommissionInvoices");

            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "TenantStripeAccounts");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "Features");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantPlanPromotions");

            migrationBuilder.DropTable(
                name: "Editions");

            migrationBuilder.DropTable(
                name: "TenantPlans");

            migrationBuilder.DropTable(
                name: "EditionCategories");
        }
    }
}
