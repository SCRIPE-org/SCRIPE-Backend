using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "entitlements");

            migrationBuilder.CreateTable(
                name: "analytics_report_preferences",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cadence = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    include_tenant_breakdown = table.Column<bool>(type: "boolean", nullable: false),
                    include_cohort_analysis = table.Column<bool>(type: "boolean", nullable: false),
                    include_health_scores = table.Column<bool>(type: "boolean", nullable: false),
                    include_forecasting = table.Column<bool>(type: "boolean", nullable: false),
                    currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    last_sent_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analytics_report_preferences", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "analytics_snapshots",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    month = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    mrr_start = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_end = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_new = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_expansion = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_contraction = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_churn = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    mrr_reactivation = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    active_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    new_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    churned_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_conversions = table.Column<int>(type: "integer", nullable: false),
                    total_revenue = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    arpu = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    admin_login_count = table.Column<int>(type: "integer", nullable: false),
                    user_login_count = table.Column<int>(type: "integer", nullable: false),
                    active_user_count = table.Column<int>(type: "integer", nullable: false),
                    total_user_count = table.Column<int>(type: "integer", nullable: false),
                    api_call_count = table.Column<int>(type: "integer", nullable: false),
                    health_score = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    previous_health_score = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    at_risk_notified = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analytics_snapshots", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "commission_invoices",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    sequence_number = table.Column<int>(type: "integer", nullable: false),
                    period_start = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    period_end = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    total_commission = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    due_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    paid_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    charge_gateway = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    charge_gateway_tx_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    auto_charge_attempts = table.Column<int>(type: "integer", nullable: false),
                    last_charge_attempt_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_charge_failure_reason = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    next_retry_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    trigger = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_commission_invoices", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "connect_platform_settings",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    global_commission_rate = table.Column<decimal>(
                        type: "numeric(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    default_payout_delay_days = table.Column<int>(type: "integer", nullable: false),
                    connect_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    commission_invoice_threshold_amount = table.Column<decimal>(
                        type: "numeric(10,2)",
                        nullable: false
                    ),
                    commission_invoice_grace_days = table.Column<int>(
                        type: "integer",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_connect_platform_settings", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "dunning_notifications",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<string>(type: "text", nullable: false),
                    sent_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    sent_to_email = table.Column<string>(type: "text", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dunning_notifications", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "edition_categories",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    description_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edition_categories", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "features",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    value_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    default_value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    module = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    category = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_visible_in_u_i = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_marketing_only = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_features", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "entitlements",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "operational_alerts",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    severity = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    detail = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    recommended_action = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    payload_json = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    resolved_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    resolved_by = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operational_alerts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "paymob_event_logs",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    paymob_event_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    event_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    attempt_count = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 1
                    ),
                    safe_metadata_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    processed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_paymob_event_logs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "pending_signup_sessions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    payment_gateway = table.Column<string>(
                        type: "character varying(40)",
                        maxLength: 40,
                        nullable: false,
                        defaultValue: "Stripe"
                    ),
                    edition_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    billing_cycle = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    contact_email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    tenant_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    stripe_payment_intent_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pending_signup_sessions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "platform_leads",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    contact_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    email = table.Column<string>(
                        type: "character varying(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    phone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    edition_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    message = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    source = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    requested_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    converted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    converted_to_tenant_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    assigned_to_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    business_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    team_size = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    primary_priority = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    parent_lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_leads", x => x.id);
                    table.ForeignKey(
                        name: "FK_platform_leads_platform_leads_parent_lead_id",
                        column: x => x.parent_lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "quota_counters",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    used = table.Column<int>(type: "integer", nullable: false),
                    reserved = table.Column<int>(type: "integer", nullable: false),
                    max = table.Column<int>(type: "integer", nullable: false),
                    pool_root_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pool_max = table.Column<int>(type: "integer", nullable: false),
                    usage_period_start_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quota_counters", x => x.id);
                    table.CheckConstraint(
                        "CK_QuotaCounters_Reserved_NonNegative",
                        "\"reserved\" >= 0"
                    );
                    table.CheckConstraint("CK_QuotaCounters_Used_NonNegative", "\"used\" >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "recurring_billing_attempts",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_type = table.Column<string>(
                        type: "character varying(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    gateway = table.Column<string>(
                        type: "character varying(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    billing_period_end_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    gateway_order_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gateway_transaction_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    failure_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    charge_started_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_reconciled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_billing_attempts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_content_settings",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    content_mode = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_content_settings", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_customer_logos",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    asset_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_real_data = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_customer_logos", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_session_answers",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    signup_session_ref = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    question_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    value_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    answered_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_session_answers", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_trust_marks",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    kind = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    asset_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_real_data = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_trust_marks", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_welcome_contents",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    headline_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    headline_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    subcopy_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    subcopy_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    cta_label_en = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    cta_label_ar = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    trusted_by_count = table.Column<int>(type: "integer", nullable: false),
                    trusted_by_label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    trusted_by_label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_welcome_contents", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "stripe_event_logs",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stripe_event_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    event_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    attempt_count = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 1
                    ),
                    safe_metadata_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    processed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stripe_event_logs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_feature_definitions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    value_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    default_value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    category = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_feature_definitions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_payment_gateways",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<int>(type: "integer", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    encrypted_api_key = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    encrypted_secret_key = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    encrypted_webhook_secret = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    merchant_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    display_label = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    is_test_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false),
                    last_verified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_payment_gateways", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_plans",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    tagline = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    badge_text = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    icon_name = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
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
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_plans", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_plans_tenant_plans_fallback_plan_id",
                        column: x => x.fallback_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_stripe_accounts",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stripe_account_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    account_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    onboarding_status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    charges_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    payouts_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    onboarding_completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    disabled_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    default_currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    country = table.Column<string>(
                        type: "character varying(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: true),
                    payout_delay_days = table.Column<int>(type: "integer", nullable: false),
                    last_payout_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    total_payouts_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total_payouts_count = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_stripe_accounts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "trial_notifications",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    sent_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    sent_to_email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trial_notifications", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "commission_charge_attempts",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    commission_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    gateway = table.Column<string>(
                        type: "character varying(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    gateway_order_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gateway_transaction_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    failure_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    charge_started_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_reconciled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_commission_charge_attempts", x => x.id);
                    table.ForeignKey(
                        name: "FK_commission_charge_attempts_commission_invoices_commission_i~",
                        column: x => x.commission_invoice_id,
                        principalSchema: "entitlements",
                        principalTable: "commission_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "commission_ledger_entries",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commission_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    gateway = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    gateway_transaction_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    gross_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    commission_rate = table.Column<decimal>(
                        type: "numeric(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    commission_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_commission_ledger_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_commission_ledger_entries_commission_invoices_commission_in~",
                        column: x => x.commission_invoice_id,
                        principalSchema: "entitlements",
                        principalTable: "commission_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "editions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    tagline = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    recommendation_labels = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tier_level = table.Column<int>(type: "integer", nullable: false),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fallback_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    overflow_policy = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false,
                        defaultValue: "Block"
                    ),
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
                    max_active_subscriptions = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: -1
                    ),
                    connect_commission_rate = table.Column<decimal>(
                        type: "numeric(5,4)",
                        nullable: true
                    ),
                    current_version = table.Column<int>(type: "integer", nullable: false),
                    stripe_product_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_editions", x => x.id);
                    table.ForeignKey(
                        name: "FK_editions_edition_categories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalSchema: "entitlements",
                        principalTable: "edition_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_editions_editions_fallback_edition_id",
                        column: x => x.fallback_edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "onboarding_questions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    question_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    min_selections = table.Column<int>(type: "integer", nullable: false),
                    max_selections = table.Column<int>(type: "integer", nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    depends_on_question_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    depends_on_answer_value = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    hint_en = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    hint_ar = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_onboarding_questions", x => x.id);
                    table.ForeignKey(
                        name: "FK_onboarding_questions_edition_categories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalSchema: "entitlements",
                        principalTable: "edition_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_feature_overrides",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_feature_overrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_feature_overrides_features_feature_id",
                        column: x => x.feature_id,
                        principalSchema: "entitlements",
                        principalTable: "features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "lead_activities",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<int>(type: "integer", nullable: false),
                    summary = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    note = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    from_status = table.Column<int>(type: "integer", nullable: true),
                    to_status = table.Column<int>(type: "integer", nullable: true),
                    actor_admin_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    actor_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    occurred_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_lead_activities_platform_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "lead_communication_logs",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    body_html = table.Column<string>(
                        type: "character varying(100000)",
                        maxLength: 100000,
                        nullable: false
                    ),
                    body_text = table.Column<string>(
                        type: "character varying(8000)",
                        maxLength: 8000,
                        nullable: false
                    ),
                    sent_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_by_admin_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    recipient_email = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    recipient_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    sent_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    template_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sender_role = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_communication_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_lead_communication_logs_platform_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "entitlements",
                        principalTable: "platform_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_plan_features",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_feature_definition_id = table.Column<Guid>(
                        type: "uuid",
                        nullable: false
                    ),
                    value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_plan_features", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_plan_features_tenant_feature_definitions_tenant_feat~",
                        column: x => x.tenant_feature_definition_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_feature_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_tenant_plan_features_tenant_plans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_plan_prices",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    billing_cycle = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_plan_prices", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_plan_prices_tenant_plans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_plan_promotions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    discount_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    discount_value = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    max_redemptions = table.Column<int>(type: "integer", nullable: true),
                    current_redemptions = table.Column<int>(type: "integer", nullable: false),
                    starts_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    minimum_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    applicable_cycles = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_auto_applied = table.Column<bool>(type: "boolean", nullable: false),
                    is_stackable = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_plan_promotions", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_plan_promotions_tenant_plans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_plan_versions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    change_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    feature_values_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    pricing_snapshot_json = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    published_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    archived_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_plan_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_plan_versions_tenant_plans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "edition_features",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    display_label_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    display_label_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_highlight = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    highlight_order = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 0
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edition_features", x => x.id);
                    table.ForeignKey(
                        name: "FK_edition_features_editions_edition_id",
                        column: x => x.edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_edition_features_features_feature_id",
                        column: x => x.feature_id,
                        principalSchema: "entitlements",
                        principalTable: "features",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "edition_prices",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    billing_cycle = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    stripe_price_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edition_prices", x => x.id);
                    table.ForeignKey(
                        name: "FK_edition_prices_editions_edition_id",
                        column: x => x.edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "edition_promotions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    discount_value = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    discount_currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    duration_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    duration_months = table.Column<int>(type: "integer", nullable: true),
                    duration_days = table.Column<int>(type: "integer", nullable: false),
                    applicable_cycle = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    promo_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    requires_code = table.Column<bool>(type: "boolean", nullable: false),
                    valid_from = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    valid_until = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    max_redemptions = table.Column<int>(type: "integer", nullable: true),
                    current_redemptions = table.Column<int>(type: "integer", nullable: false),
                    first_time_only = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    stripe_coupon_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    stripe_promotion_code_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    sync_status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    sync_error = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    last_synced_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edition_promotions", x => x.id);
                    table.ForeignKey(
                        name: "FK_edition_promotions_editions_edition_id",
                        column: x => x.edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "edition_versions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    change_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    rollout_strategy = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    scheduled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    canary_percentage = table.Column<int>(type: "integer", nullable: true),
                    feature_values_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    pricing_snapshot_json = table.Column<string>(
                        type: "character varying(8000)",
                        maxLength: 8000,
                        nullable: true
                    ),
                    completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    canceled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edition_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_edition_versions_editions_edition_id",
                        column: x => x.edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "recommendation_rules",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    edition_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    condition_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    recommended_tier_level = table.Column<int>(type: "integer", nullable: true),
                    recommended_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    score_bonus = table.Column<int>(type: "integer", nullable: false),
                    reason_en = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    reason_ar = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recommendation_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_recommendation_rules_edition_categories_edition_category_id",
                        column: x => x.edition_category_id,
                        principalSchema: "entitlements",
                        principalTable: "edition_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_recommendation_rules_editions_recommended_edition_id",
                        column: x => x.recommended_edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_subscriptions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    start_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    trial_ends_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    grace_period_ends_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    expiry_behavior = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    downgraded_from_edition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    downgraded_from_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    downgraded_from_end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    downgraded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    suspension_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    base_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    adjustment_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total_amount_usd = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    exchange_rate_to_usd = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                    is_custom_price = table.Column<bool>(type: "boolean", nullable: false),
                    negotiated_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        nullable: true
                    ),
                    applied_promotion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    applied_promo_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    applied_promotion_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    promotion_discount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    payment_gateway = table.Column<int>(type: "integer", nullable: false),
                    gateway_customer_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gateway_subscription_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gateway_checkout_session_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    promotion_expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    refund_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    refund_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    refunded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    refund_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_subscriptions_editions_downgraded_from_edition_id",
                        column: x => x.downgraded_from_edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_tenant_subscriptions_editions_edition_id",
                        column: x => x.edition_id,
                        principalSchema: "entitlements",
                        principalTable: "editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "onboarding_answer_options",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    onboarding_question_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    sublabel_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    sublabel_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    signal_weight = table.Column<int>(type: "integer", nullable: false),
                    relevance_boost = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_onboarding_answer_options", x => x.id);
                    table.ForeignKey(
                        name: "FK_onboarding_answer_options_onboarding_questions_onboarding_q~",
                        column: x => x.onboarding_question_id,
                        principalSchema: "entitlements",
                        principalTable: "onboarding_questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "override_cost_adjustments",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    override_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_usd = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_override_cost_adjustments", x => x.id);
                    table.ForeignKey(
                        name: "FK_override_cost_adjustments_tenant_feature_overrides_override~",
                        column: x => x.override_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_feature_overrides",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "user_subscriptions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    started_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    cancelled_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    trial_ends_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_auto_renew = table.Column<bool>(type: "boolean", nullable: false),
                    external_ref = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    tenant_plan_version_number = table.Column<int>(type: "integer", nullable: true),
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    promotion_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    original_price = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    payment_method = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    external_payment_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    grace_period_ends_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    suspended_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_self_service = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_subscriptions_tenant_plan_promotions_promotion_id",
                        column: x => x.promotion_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plan_promotions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_user_subscriptions_tenant_plans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "gateway_price_mappings",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_price_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    gateway_product_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    gateway_plan_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    gateway_metadata = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_verified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gateway_price_mappings", x => x.id);
                    table.ForeignKey(
                        name: "FK_gateway_price_mappings_edition_prices_edition_price_id",
                        column: x => x.edition_price_id,
                        principalSchema: "entitlements",
                        principalTable: "edition_prices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "promotion_redemptions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    promotion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    redeemed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promotion_redemptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_promotion_redemptions_edition_promotions_promotion_id",
                        column: x => x.promotion_id,
                        principalSchema: "entitlements",
                        principalTable: "edition_promotions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "invoices",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    sequence_number = table
                        .Column<int>(type: "integer", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    sub_total = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    tax_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    due_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    paid_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    billing_cycle = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    stripe_invoice_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    stripe_payment_intent_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    pdf_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invoices", x => x.id);
                    table.ForeignKey(
                        name: "FK_invoices_tenant_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "trial_snapshots",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_count = table.Column<int>(type: "integer", nullable: false),
                    role_count = table.Column<int>(type: "integer", nullable: false),
                    sub_tenant_count = table.Column<int>(type: "integer", nullable: false),
                    user_group_count = table.Column<int>(type: "integer", nullable: false),
                    captured_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trial_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "FK_trial_snapshots_tenant_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "onboarding_answer_option_conditions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    answer_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    depends_on_question_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    match_values_raw = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    match_mode = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_onboarding_answer_option_conditions", x => x.id);
                    table.ForeignKey(
                        name: "FK_onboarding_answer_option_conditions_onboarding_answer_optio~",
                        column: x => x.answer_option_id,
                        principalSchema: "entitlements",
                        principalTable: "onboarding_answer_options",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "platform_commissions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_stripe_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stripe_payment_intent_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    stripe_transfer_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    stripe_charge_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gross_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    commission_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    commission_rate = table.Column<decimal>(
                        type: "numeric(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    net_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    collected_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    refunded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    refunded_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_commissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_platform_commissions_tenant_stripe_accounts_tenant_stripe_a~",
                        column: x => x.tenant_stripe_account_id,
                        principalSchema: "entitlements",
                        principalTable: "tenant_stripe_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_platform_commissions_user_subscriptions_user_subscription_id",
                        column: x => x.user_subscription_id,
                        principalSchema: "entitlements",
                        principalTable: "user_subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "invoice_line_items",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invoice_line_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_invoice_line_items_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalSchema: "entitlements",
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payment_transactions",
                schema: "entitlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    gateway_transaction_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    gateway_customer_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    failure_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    gateway_response = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    processed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    refunded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_transactions", x => x.id);
                    table.ForeignKey(
                        name: "FK_payment_transactions_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalSchema: "entitlements",
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_report_preferences_admin_id",
                schema: "entitlements",
                table: "analytics_report_preferences",
                column: "admin_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_report_preferences_cadence",
                schema: "entitlements",
                table: "analytics_report_preferences",
                column: "cadence"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_report_preferences_is_deleted",
                schema: "entitlements",
                table: "analytics_report_preferences",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_snapshots_health_score",
                schema: "entitlements",
                table: "analytics_snapshots",
                column: "health_score"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_snapshots_is_deleted",
                schema: "entitlements",
                table: "analytics_snapshots",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_snapshots_month",
                schema: "entitlements",
                table: "analytics_snapshots",
                column: "month"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_snapshots_tenant_id",
                schema: "entitlements",
                table: "analytics_snapshots",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_analytics_snapshots_tenant_id_month",
                schema: "entitlements",
                table: "analytics_snapshots",
                columns: new[] { "tenant_id", "month" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_commission_invoice_id_sequence",
                schema: "entitlements",
                table: "commission_charge_attempts",
                columns: new[] { "commission_invoice_id", "sequence" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_gateway_order_id",
                schema: "entitlements",
                table: "commission_charge_attempts",
                column: "gateway_order_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_gateway_transaction_id",
                schema: "entitlements",
                table: "commission_charge_attempts",
                column: "gateway_transaction_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_idempotency_key",
                schema: "entitlements",
                table: "commission_charge_attempts",
                column: "idempotency_key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_is_deleted",
                schema: "entitlements",
                table: "commission_charge_attempts",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_status_charge_started_at",
                schema: "entitlements",
                table: "commission_charge_attempts",
                columns: new[] { "status", "charge_started_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_charge_attempts_tenant_id",
                schema: "entitlements",
                table: "commission_charge_attempts",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_invoices_invoice_number",
                schema: "entitlements",
                table: "commission_invoices",
                column: "invoice_number",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_invoices_status_next_retry_at",
                schema: "entitlements",
                table: "commission_invoices",
                columns: new[] { "status", "next_retry_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_invoices_tenant_id_status",
                schema: "entitlements",
                table: "commission_invoices",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_ledger_entries_commission_invoice_id",
                schema: "entitlements",
                table: "commission_ledger_entries",
                column: "commission_invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_ledger_entries_gateway_transaction_id",
                schema: "entitlements",
                table: "commission_ledger_entries",
                column: "gateway_transaction_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_ledger_entries_status",
                schema: "entitlements",
                table: "commission_ledger_entries",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_commission_ledger_entries_tenant_id_status",
                schema: "entitlements",
                table: "commission_ledger_entries",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_connect_platform_settings_is_deleted",
                schema: "entitlements",
                table: "connect_platform_settings",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_categories_is_deleted",
                schema: "entitlements",
                table: "edition_categories",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_categories_name",
                schema: "entitlements",
                table: "edition_categories",
                column: "name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_categories_sort_order",
                schema: "entitlements",
                table: "edition_categories",
                column: "sort_order"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_features_edition_id",
                schema: "entitlements",
                table: "edition_features",
                column: "edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_features_edition_id_feature_id",
                schema: "entitlements",
                table: "edition_features",
                columns: new[] { "edition_id", "feature_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_features_feature_id",
                schema: "entitlements",
                table: "edition_features",
                column: "feature_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_features_is_deleted",
                schema: "entitlements",
                table: "edition_features",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_prices_edition_id",
                schema: "entitlements",
                table: "edition_prices",
                column: "edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_prices_edition_id_currency_billing_cycle",
                schema: "entitlements",
                table: "edition_prices",
                columns: new[] { "edition_id", "currency", "billing_cycle" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_prices_is_deleted",
                schema: "entitlements",
                table: "edition_prices",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_edition_id",
                schema: "entitlements",
                table: "edition_promotions",
                column: "edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_edition_id_promo_code",
                schema: "entitlements",
                table: "edition_promotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_is_active",
                schema: "entitlements",
                table: "edition_promotions",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_is_deleted",
                schema: "entitlements",
                table: "edition_promotions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_stripe_coupon_id",
                schema: "entitlements",
                table: "edition_promotions",
                column: "stripe_coupon_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_promotions_sync_status",
                schema: "entitlements",
                table: "edition_promotions",
                column: "sync_status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_versions_edition_id_version_number",
                schema: "entitlements",
                table: "edition_versions",
                columns: new[] { "edition_id", "version_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_versions_is_deleted",
                schema: "entitlements",
                table: "edition_versions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_edition_versions_status",
                schema: "entitlements",
                table: "edition_versions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_created_by_tenant_id",
                schema: "entitlements",
                table: "editions",
                column: "created_by_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_edition_category_id",
                schema: "entitlements",
                table: "editions",
                column: "edition_category_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_fallback_edition_id",
                schema: "entitlements",
                table: "editions",
                column: "fallback_edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_is_deleted",
                schema: "entitlements",
                table: "editions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_is_retired",
                schema: "entitlements",
                table: "editions",
                column: "is_retired"
            );

            migrationBuilder.CreateIndex(
                name: "IX_editions_name",
                schema: "entitlements",
                table: "editions",
                column: "name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_features_category",
                schema: "entitlements",
                table: "features",
                column: "category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_features_is_deleted",
                schema: "entitlements",
                table: "features",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_features_module",
                schema: "entitlements",
                table: "features",
                column: "module"
            );

            migrationBuilder.CreateIndex(
                name: "IX_features_name",
                schema: "entitlements",
                table: "features",
                column: "name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                schema: "entitlements",
                table: "gateway_price_mappings",
                columns: new[] { "edition_price_id", "gateway" },
                unique: true,
                filter: "\"is_active\" = true"
            );

            migrationBuilder.CreateIndex(
                name: "IX_gateway_price_mappings_gateway_plan_id",
                schema: "entitlements",
                table: "gateway_price_mappings",
                column: "gateway_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_gateway_price_mappings_gateway_product_id",
                schema: "entitlements",
                table: "gateway_price_mappings",
                column: "gateway_product_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entitlements_InboxMessages_ProcessedOn",
                schema: "entitlements",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoice_line_items_invoice_id",
                schema: "entitlements",
                table: "invoice_line_items",
                column: "invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoice_line_items_is_deleted",
                schema: "entitlements",
                table: "invoice_line_items",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_invoice_number",
                schema: "entitlements",
                table: "invoices",
                column: "invoice_number",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_is_deleted",
                schema: "entitlements",
                table: "invoices",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_status",
                schema: "entitlements",
                table: "invoices",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_stripe_invoice_id",
                schema: "entitlements",
                table: "invoices",
                column: "stripe_invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_subscription_id",
                schema: "entitlements",
                table: "invoices",
                column: "subscription_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_invoices_tenant_id",
                schema: "entitlements",
                table: "invoices",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_activities_lead_id_occurred_at",
                schema: "entitlements",
                table: "lead_activities",
                columns: new[] { "lead_id", "occurred_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_lead_id",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "lead_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_sent_at",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "sent_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_lead_communication_logs_sent_by_admin_id",
                schema: "entitlements",
                table: "lead_communication_logs",
                column: "sent_by_admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_option_conditions_answer_option_id",
                schema: "entitlements",
                table: "onboarding_answer_option_conditions",
                column: "answer_option_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_option_conditions_depends_on_question_key",
                schema: "entitlements",
                table: "onboarding_answer_option_conditions",
                column: "depends_on_question_key"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_option_conditions_is_deleted",
                schema: "entitlements",
                table: "onboarding_answer_option_conditions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_options_is_deleted",
                schema: "entitlements",
                table: "onboarding_answer_options",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_options_onboarding_question_id_value",
                schema: "entitlements",
                table: "onboarding_answer_options",
                columns: new[] { "onboarding_question_id", "value" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_answer_options_sort_order",
                schema: "entitlements",
                table: "onboarding_answer_options",
                column: "sort_order"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_questions_edition_category_id",
                schema: "entitlements",
                table: "onboarding_questions",
                column: "edition_category_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_questions_is_deleted",
                schema: "entitlements",
                table: "onboarding_questions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_questions_key",
                schema: "entitlements",
                table: "onboarding_questions",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_onboarding_questions_sort_order",
                schema: "entitlements",
                table: "onboarding_questions",
                column: "sort_order"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_alerts_created_at",
                schema: "entitlements",
                table: "operational_alerts",
                column: "created_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_alerts_severity",
                schema: "entitlements",
                table: "operational_alerts",
                column: "severity"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_alerts_status",
                schema: "entitlements",
                table: "operational_alerts",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_alerts_type",
                schema: "entitlements",
                table: "operational_alerts",
                column: "type"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entitlements_OutboxMessages_ProcessedOn",
                schema: "entitlements",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_override_cost_adjustments_is_deleted",
                schema: "entitlements",
                table: "override_cost_adjustments",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_override_cost_adjustments_override_id",
                schema: "entitlements",
                table: "override_cost_adjustments",
                column: "override_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_transactions_gateway_transaction_id",
                schema: "entitlements",
                table: "payment_transactions",
                column: "gateway_transaction_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_transactions_invoice_id",
                schema: "entitlements",
                table: "payment_transactions",
                column: "invoice_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_transactions_is_deleted",
                schema: "entitlements",
                table: "payment_transactions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_transactions_status",
                schema: "entitlements",
                table: "payment_transactions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payment_transactions_tenant_id",
                schema: "entitlements",
                table: "payment_transactions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_paymob_event_logs_is_deleted",
                schema: "entitlements",
                table: "paymob_event_logs",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_paymob_event_logs_paymob_event_id",
                schema: "entitlements",
                table: "paymob_event_logs",
                column: "paymob_event_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_paymob_event_logs_status_processed_at",
                schema: "entitlements",
                table: "paymob_event_logs",
                columns: new[] { "status", "processed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_pending_signup_sessions_contact_email",
                schema: "entitlements",
                table: "pending_signup_sessions",
                column: "contact_email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_pending_signup_sessions_is_deleted",
                schema: "entitlements",
                table: "pending_signup_sessions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_pending_signup_sessions_session_id",
                schema: "entitlements",
                table: "pending_signup_sessions",
                column: "session_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_pending_signup_sessions_status_expires_at_is_deleted",
                schema: "entitlements",
                table: "pending_signup_sessions",
                columns: new[] { "status", "expires_at", "is_deleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_pending_signup_sessions_status_modified_at_created_at",
                schema: "entitlements",
                table: "pending_signup_sessions",
                columns: new[] { "status", "modified_at", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_is_deleted",
                schema: "entitlements",
                table: "platform_commissions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_status",
                schema: "entitlements",
                table: "platform_commissions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_stripe_payment_intent_id",
                schema: "entitlements",
                table: "platform_commissions",
                column: "stripe_payment_intent_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_tenant_id",
                schema: "entitlements",
                table: "platform_commissions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_tenant_id_created_at",
                schema: "entitlements",
                table: "platform_commissions",
                columns: new[] { "tenant_id", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_tenant_stripe_account_id",
                schema: "entitlements",
                table: "platform_commissions",
                column: "tenant_stripe_account_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_commissions_user_subscription_id",
                schema: "entitlements",
                table: "platform_commissions",
                column: "user_subscription_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_email",
                schema: "entitlements",
                table: "platform_leads",
                column: "email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_email_company_name_requested_at",
                schema: "entitlements",
                table: "platform_leads",
                columns: new[] { "email", "company_name", "requested_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_parent_lead_id",
                schema: "entitlements",
                table: "platform_leads",
                column: "parent_lead_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_requested_at",
                schema: "entitlements",
                table: "platform_leads",
                column: "requested_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_platform_leads_status",
                schema: "entitlements",
                table: "platform_leads",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_promotion_redemptions_promotion_id",
                schema: "entitlements",
                table: "promotion_redemptions",
                column: "promotion_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_promotion_redemptions_promotion_id_email_hash",
                schema: "entitlements",
                table: "promotion_redemptions",
                columns: new[] { "promotion_id", "email_hash" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_promotion_redemptions_redeemed_at",
                schema: "entitlements",
                table: "promotion_redemptions",
                column: "redeemed_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_promotion_redemptions_tenant_id",
                schema: "entitlements",
                table: "promotion_redemptions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_counters_is_deleted",
                schema: "entitlements",
                table: "quota_counters",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_counters_pool_root_tenant_id",
                schema: "entitlements",
                table: "quota_counters",
                column: "pool_root_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_counters_pool_root_tenant_id_resource_type_is_deleted",
                schema: "entitlements",
                table: "quota_counters",
                columns: new[] { "pool_root_tenant_id", "resource_type", "is_deleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_counters_tenant_id",
                schema: "entitlements",
                table: "quota_counters",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_quota_counters_tenant_id_resource_type",
                schema: "entitlements",
                table: "quota_counters",
                columns: new[] { "tenant_id", "resource_type" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_recommendation_rules_edition_category_id",
                schema: "entitlements",
                table: "recommendation_rules",
                column: "edition_category_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recommendation_rules_is_deleted",
                schema: "entitlements",
                table: "recommendation_rules",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recommendation_rules_priority",
                schema: "entitlements",
                table: "recommendation_rules",
                column: "priority"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recommendation_rules_recommended_edition_id",
                schema: "entitlements",
                table: "recommendation_rules",
                column: "recommended_edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_gateway_order_id",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                column: "gateway_order_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_gateway_status_charge_started_at",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                columns: new[] { "gateway", "status", "charge_started_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_gateway_transaction_id",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                column: "gateway_transaction_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_idempotency_key",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                column: "idempotency_key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_is_deleted",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_subscription_id_billing_period_e~",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                columns: new[] { "subscription_id", "billing_period_end_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_recurring_billing_attempts_tenant_id",
                schema: "entitlements",
                table: "recurring_billing_attempts",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_content_settings_key",
                schema: "entitlements",
                table: "signup_content_settings",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_customer_logos_is_deleted",
                schema: "entitlements",
                table: "signup_customer_logos",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_customer_logos_key",
                schema: "entitlements",
                table: "signup_customer_logos",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_customer_logos_sort_order",
                schema: "entitlements",
                table: "signup_customer_logos",
                column: "sort_order"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_session_answers_is_deleted",
                schema: "entitlements",
                table: "signup_session_answers",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_session_answers_signup_session_ref",
                schema: "entitlements",
                table: "signup_session_answers",
                column: "signup_session_ref"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_session_answers_signup_session_ref_question_key",
                schema: "entitlements",
                table: "signup_session_answers",
                columns: new[] { "signup_session_ref", "question_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_trust_marks_is_deleted",
                schema: "entitlements",
                table: "signup_trust_marks",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_trust_marks_key",
                schema: "entitlements",
                table: "signup_trust_marks",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_trust_marks_sort_order",
                schema: "entitlements",
                table: "signup_trust_marks",
                column: "sort_order"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_welcome_contents_is_deleted",
                schema: "entitlements",
                table: "signup_welcome_contents",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_welcome_contents_key",
                schema: "entitlements",
                table: "signup_welcome_contents",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_stripe_event_logs_is_deleted",
                schema: "entitlements",
                table: "stripe_event_logs",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_stripe_event_logs_status_processed_at",
                schema: "entitlements",
                table: "stripe_event_logs",
                columns: new[] { "status", "processed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_stripe_event_logs_stripe_event_id",
                schema: "entitlements",
                table: "stripe_event_logs",
                column: "stripe_event_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_definitions_is_deleted",
                schema: "entitlements",
                table: "tenant_feature_definitions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_definitions_tenant_id",
                schema: "entitlements",
                table: "tenant_feature_definitions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_definitions_tenant_id_key",
                schema: "entitlements",
                table: "tenant_feature_definitions",
                columns: new[] { "tenant_id", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_overrides_feature_id",
                schema: "entitlements",
                table: "tenant_feature_overrides",
                column: "feature_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_overrides_is_deleted",
                schema: "entitlements",
                table: "tenant_feature_overrides",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_overrides_tenant_id",
                schema: "entitlements",
                table: "tenant_feature_overrides",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_feature_overrides_tenant_id_feature_id",
                schema: "entitlements",
                table: "tenant_feature_overrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                schema: "entitlements",
                table: "tenant_payment_gateways",
                columns: new[] { "tenant_id", "gateway" },
                unique: true,
                filter: "\"is_deleted\" = false"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_features_tenant_feature_definition_id",
                schema: "entitlements",
                table: "tenant_plan_features",
                column: "tenant_feature_definition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_features_tenant_plan_id",
                schema: "entitlements",
                table: "tenant_plan_features",
                column: "tenant_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_features_tenant_plan_id_tenant_feature_definiti~",
                schema: "entitlements",
                table: "tenant_plan_features",
                columns: new[] { "tenant_plan_id", "tenant_feature_definition_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_prices_tenant_plan_id",
                schema: "entitlements",
                table: "tenant_plan_prices",
                column: "tenant_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_prices_tenant_plan_id_currency_billing_cycle",
                schema: "entitlements",
                table: "tenant_plan_prices",
                columns: new[] { "tenant_plan_id", "currency", "billing_cycle" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_promotions_is_deleted",
                schema: "entitlements",
                table: "tenant_plan_promotions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_promotions_tenant_id",
                schema: "entitlements",
                table: "tenant_plan_promotions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_promotions_tenant_id_code",
                schema: "entitlements",
                table: "tenant_plan_promotions",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_promotions_tenant_plan_id",
                schema: "entitlements",
                table: "tenant_plan_promotions",
                column: "tenant_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_versions_is_deleted",
                schema: "entitlements",
                table: "tenant_plan_versions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_versions_status",
                schema: "entitlements",
                table: "tenant_plan_versions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_versions_tenant_plan_id",
                schema: "entitlements",
                table: "tenant_plan_versions",
                column: "tenant_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plan_versions_tenant_plan_id_version_number",
                schema: "entitlements",
                table: "tenant_plan_versions",
                columns: new[] { "tenant_plan_id", "version_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_fallback_plan_id",
                schema: "entitlements",
                table: "tenant_plans",
                column: "fallback_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_is_active",
                schema: "entitlements",
                table: "tenant_plans",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_is_deleted",
                schema: "entitlements",
                table: "tenant_plans",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_is_public",
                schema: "entitlements",
                table: "tenant_plans",
                column: "is_public"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_status",
                schema: "entitlements",
                table: "tenant_plans",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_tenant_id",
                schema: "entitlements",
                table: "tenant_plans",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_tenant_id_name",
                schema: "entitlements",
                table: "tenant_plans",
                columns: new[] { "tenant_id", "name" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_plans_tenant_id_sort_order",
                schema: "entitlements",
                table: "tenant_plans",
                columns: new[] { "tenant_id", "sort_order" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_stripe_accounts_is_deleted",
                schema: "entitlements",
                table: "tenant_stripe_accounts",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_stripe_accounts_onboarding_status",
                schema: "entitlements",
                table: "tenant_stripe_accounts",
                column: "onboarding_status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_stripe_accounts_stripe_account_id",
                schema: "entitlements",
                table: "tenant_stripe_accounts",
                column: "stripe_account_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_stripe_accounts_tenant_id",
                schema: "entitlements",
                table: "tenant_stripe_accounts",
                column: "tenant_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_downgraded_from_edition_id",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "downgraded_from_edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_edition_id",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "edition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_gateway_subscription_id",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "gateway_subscription_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_grace_period_ends_at",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "grace_period_ends_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_is_deleted",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_tenant_id",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_tenant_id_type_status",
                schema: "entitlements",
                table: "tenant_subscriptions",
                columns: new[] { "tenant_id", "type", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_subscriptions_trial_ends_at",
                schema: "entitlements",
                table: "tenant_subscriptions",
                column: "trial_ends_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_trial_notifications_is_deleted",
                schema: "entitlements",
                table: "trial_notifications",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_trial_notifications_subscription_id_stage",
                schema: "entitlements",
                table: "trial_notifications",
                columns: new[] { "subscription_id", "stage" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_trial_notifications_tenant_id",
                schema: "entitlements",
                table: "trial_notifications",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_trial_snapshots_subscription_id",
                schema: "entitlements",
                table: "trial_snapshots",
                column: "subscription_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_expires_at",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_is_deleted",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_promotion_id",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "promotion_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_status",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_tenant_id",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_tenant_plan_id",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "tenant_plan_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_trial_ends_at",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "trial_ends_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_user_id",
                schema: "entitlements",
                table: "user_subscriptions",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_subscriptions_user_id_tenant_id_status",
                schema: "entitlements",
                table: "user_subscriptions",
                columns: new[] { "user_id", "tenant_id", "status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analytics_report_preferences",
                schema: "entitlements"
            );

            migrationBuilder.DropTable(name: "analytics_snapshots", schema: "entitlements");

            migrationBuilder.DropTable(name: "commission_charge_attempts", schema: "entitlements");

            migrationBuilder.DropTable(name: "commission_ledger_entries", schema: "entitlements");

            migrationBuilder.DropTable(name: "connect_platform_settings", schema: "entitlements");

            migrationBuilder.DropTable(name: "dunning_notifications", schema: "entitlements");

            migrationBuilder.DropTable(name: "edition_features", schema: "entitlements");

            migrationBuilder.DropTable(name: "edition_versions", schema: "entitlements");

            migrationBuilder.DropTable(name: "gateway_price_mappings", schema: "entitlements");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "entitlements");

            migrationBuilder.DropTable(name: "invoice_line_items", schema: "entitlements");

            migrationBuilder.DropTable(name: "lead_activities", schema: "entitlements");

            migrationBuilder.DropTable(name: "lead_communication_logs", schema: "entitlements");

            migrationBuilder.DropTable(
                name: "onboarding_answer_option_conditions",
                schema: "entitlements"
            );

            migrationBuilder.DropTable(name: "operational_alerts", schema: "entitlements");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "entitlements");

            migrationBuilder.DropTable(name: "override_cost_adjustments", schema: "entitlements");

            migrationBuilder.DropTable(name: "payment_transactions", schema: "entitlements");

            migrationBuilder.DropTable(name: "paymob_event_logs", schema: "entitlements");

            migrationBuilder.DropTable(name: "pending_signup_sessions", schema: "entitlements");

            migrationBuilder.DropTable(name: "platform_commissions", schema: "entitlements");

            migrationBuilder.DropTable(name: "promotion_redemptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "quota_counters", schema: "entitlements");

            migrationBuilder.DropTable(name: "recommendation_rules", schema: "entitlements");

            migrationBuilder.DropTable(name: "recurring_billing_attempts", schema: "entitlements");

            migrationBuilder.DropTable(name: "signup_content_settings", schema: "entitlements");

            migrationBuilder.DropTable(name: "signup_customer_logos", schema: "entitlements");

            migrationBuilder.DropTable(name: "signup_session_answers", schema: "entitlements");

            migrationBuilder.DropTable(name: "signup_trust_marks", schema: "entitlements");

            migrationBuilder.DropTable(name: "signup_welcome_contents", schema: "entitlements");

            migrationBuilder.DropTable(name: "stripe_event_logs", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_payment_gateways", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_plan_features", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_plan_prices", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_plan_versions", schema: "entitlements");

            migrationBuilder.DropTable(name: "trial_notifications", schema: "entitlements");

            migrationBuilder.DropTable(name: "trial_snapshots", schema: "entitlements");

            migrationBuilder.DropTable(name: "commission_invoices", schema: "entitlements");

            migrationBuilder.DropTable(name: "edition_prices", schema: "entitlements");

            migrationBuilder.DropTable(name: "platform_leads", schema: "entitlements");

            migrationBuilder.DropTable(name: "onboarding_answer_options", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_feature_overrides", schema: "entitlements");

            migrationBuilder.DropTable(name: "invoices", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_stripe_accounts", schema: "entitlements");

            migrationBuilder.DropTable(name: "user_subscriptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "edition_promotions", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_feature_definitions", schema: "entitlements");

            migrationBuilder.DropTable(name: "onboarding_questions", schema: "entitlements");

            migrationBuilder.DropTable(name: "features", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_subscriptions", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_plan_promotions", schema: "entitlements");

            migrationBuilder.DropTable(name: "editions", schema: "entitlements");

            migrationBuilder.DropTable(name: "tenant_plans", schema: "entitlements");

            migrationBuilder.DropTable(name: "edition_categories", schema: "entitlements");
        }
    }
}
