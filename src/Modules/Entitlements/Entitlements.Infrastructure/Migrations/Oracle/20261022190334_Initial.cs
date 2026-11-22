using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "ENTITLEMENTS");

            migrationBuilder.CreateTable(
                name: "ANALYTICS_REPORT_PREFERENCES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CADENCE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    INCLUDE_TENANT_BREAKDOWN = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    INCLUDE_COHORT_ANALYSIS = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    INCLUDE_HEALTH_SCORES = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    INCLUDE_FORECASTING = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    LAST_SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ANALYTICS_REPORT_PREFERENCES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "ANALYTICS_SNAPSHOTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MONTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    MRR_START = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_END = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_NEW = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_EXPANSION = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_CONTRACTION = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_CHURN = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MRR_REACTIVATION = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ACTIVE_SUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEW_SUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHURNED_SUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIAL_SUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIAL_CONVERSIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_REVENUE = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ARPU = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    ADMIN_LOGIN_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USER_LOGIN_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_USER_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_USER_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    API_CALL_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HEALTH_SCORE = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    PREVIOUS_HEALTH_SCORE = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    AT_RISK_NOTIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ANALYTICS_SNAPSHOTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "COMMISSION_INVOICES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    SEQUENCE_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PERIOD_START = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PERIOD_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TOTAL_COMMISSION = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PAID_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CHARGE_GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    CHARGE_GATEWAY_TX_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    AUTO_CHARGE_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_CHARGE_ATTEMPT_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    LAST_CHARGE_FAILURE_REASON = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NEXT_RETRY_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIGGER = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_INVOICES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "CONNECT_PLATFORM_SETTINGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GLOBAL_COMMISSION_RATE = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    DEFAULT_PAYOUT_DELAY_DAYS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    CONNECT_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COMMISSION_INVOICE_THRESHOLD_AMOUNT = table.Column<decimal>(
                        type: "decimal(10,2)",
                        nullable: false
                    ),
                    COMMISSION_INVOICE_GRACE_DAYS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONNECT_PLATFORM_SETTINGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "DUNNING_NOTIFICATIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE = table.Column<string>(type: "CLOB", nullable: false),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENT_TO_EMAIL = table.Column<string>(type: "CLOB", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DUNNING_NOTIFICATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITION_CATEGORIES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DISPLAY_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DISPLAY_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITION_CATEGORIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "FEATURES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DISPLAY_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DISPLAY_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    VALUE_TYPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DEFAULT_VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    MODULE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_VISIBLE_IN_U_I = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_MARKETING_ONLY = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FEATURES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                }
            );

            migrationBuilder.CreateTable(
                name: "OPERATIONAL_ALERTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    SEVERITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    DETAIL = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RECOMMENDED_ACTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    PAYLOAD_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    RESOLVED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RESOLVED_BY = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OPERATIONAL_ALERTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYMOB_EVENT_LOGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYMOB_EVENT_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EVENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ATTEMPT_COUNT = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 1
                    ),
                    SAFE_METADATA_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PROCESSED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMOB_EVENT_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PENDING_SIGNUP_SESSIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    PAYMENT_GATEWAY = table.Column<string>(
                        type: "VARCHAR2(40)",
                        maxLength: 40,
                        nullable: false,
                        defaultValue: "Stripe"
                    ),
                    EDITION_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    BILLING_CYCLE = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    CONTACT_EMAIL = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TENANT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    STRIPE_PAYMENT_INTENT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PENDING_SIGNUP_SESSIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PLATFORM_LEADS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EDITION_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    MESSAGE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    SOURCE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    REQUESTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CONVERTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTED_TO_TENANT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ASSIGNED_TO_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    BUSINESS_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    TEAM_SIZE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    PRIMARY_PRIORITY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PARENT_LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLATFORM_LEADS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLATFORM_LEADS_PLATFORM_LEADS_PARENT_LEAD_ID",
                        column: x => x.PARENT_LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "QUOTA_COUNTERS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    USED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESERVED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    POOL_ROOT_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    POOL_MAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USAGE_PERIOD_START_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUOTA_COUNTERS", x => x.ID);
                    table.CheckConstraint(
                        "CK_QuotaCounters_Reserved_NonNegative",
                        "\"RESERVED\" >= 0"
                    );
                    table.CheckConstraint("CK_QuotaCounters_Used_NonNegative", "\"USED\" >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "RECURRING_BILLING_ATTEMPTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT_TYPE = table.Column<string>(
                        type: "NVARCHAR2(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    BILLING_PERIOD_END_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    ATTEMPT_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAY_ORDER_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GATEWAY_TRANSACTION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    FAILURE_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CHARGE_STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_RECONCILED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RECURRING_BILLING_ATTEMPTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_CONTENT_SETTINGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CONTENT_MODE = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_CONTENT_SETTINGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_CUSTOMER_LOGOS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ASSET_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_REAL_DATA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_CUSTOMER_LOGOS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_SESSION_ANSWERS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SIGNUP_SESSION_REF = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    QUESTION_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    VALUE_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ANSWERED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_SESSION_ANSWERS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_TRUST_MARKS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    KIND = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ASSET_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_REAL_DATA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_TRUST_MARKS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_WELCOME_CONTENTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HEADLINE_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    HEADLINE_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SUBCOPY_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SUBCOPY_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CTA_LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CTA_LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TRUSTED_BY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRUSTED_BY_LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TRUSTED_BY_LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_WELCOME_CONTENTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STRIPE_EVENT_LOGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STRIPE_EVENT_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EVENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ATTEMPT_COUNT = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 1
                    ),
                    SAFE_METADATA_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PROCESSED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STRIPE_EVENT_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_FEATURE_DEFINITIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DISPLAY_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DISPLAY_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    VALUE_TYPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DEFAULT_VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_FEATURE_DEFINITIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PAYMENT_GATEWAYS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENCRYPTED_API_KEY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ENCRYPTED_SECRET_KEY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ENCRYPTED_WEBHOOK_SECRET = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    MERCHANT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    DISPLAY_LABEL = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    IS_TEST_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_VERIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PAYMENT_GATEWAYS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PLANS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DISPLAY_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DISPLAY_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    TAGLINE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_PUBLIC = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_RETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BADGE_TEXT = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    ICON_NAME = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    MAX_SUBSCRIBERS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAX_USERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ALLOW_MONTHLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_YEARLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_LIFETIME = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_TRIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SELF_SERVICE_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    IS_CONTACT_SALES_ONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIAL_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIAL_IS_FREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIAL_DISCOUNT_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_PERIOD_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FALLBACK_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIER_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PLANS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PLANS_TENANT_PLANS_FALLBACK_PLAN_ID",
                        column: x => x.FALLBACK_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_STRIPE_ACCOUNTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STRIPE_ACCOUNT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    ACCOUNT_TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ONBOARDING_STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CHARGES_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PAYOUTS_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ONBOARDING_COMPLETED_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    DISABLED_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    DEFAULT_CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    COUNTRY = table.Column<string>(
                        type: "VARCHAR2(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    COMMISSION_RATE = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    PAYOUT_DELAY_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_PAYOUT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TOTAL_PAYOUTS_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL_PAYOUTS_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_STRIPE_ACCOUNTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TRIAL_NOTIFICATIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENT_TO_EMAIL = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRIAL_NOTIFICATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "COMMISSION_CHARGE_ATTEMPTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    COMMISSION_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SEQUENCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(40)",
                        maxLength: 40,
                        nullable: false
                    ),
                    IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GATEWAY_ORDER_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GATEWAY_TRANSACTION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    FAILURE_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CHARGE_STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_RECONCILED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_CHARGE_ATTEMPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                        column: x => x.COMMISSION_INVOICE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "COMMISSION_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "COMMISSION_LEDGER_ENTRIES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYMENT_TRANSACTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMISSION_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GATEWAY_TRANSACTION_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GROSS_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    COMMISSION_RATE = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    COMMISSION_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMMISSION_LEDGER_ENTRIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                        column: x => x.COMMISSION_INVOICE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "COMMISSION_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DISPLAY_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DISPLAY_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    TAGLINE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    RECOMMENDATION_LABELS = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_RETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EDITION_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIER_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATED_BY_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FALLBACK_EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OVERFLOW_POLICY = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false,
                        defaultValue: "Block"
                    ),
                    ALLOW_MONTHLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_YEARLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_LIFETIME = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_TRIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SELF_SERVICE_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    IS_CONTACT_SALES_ONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIAL_DURATION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIAL_IS_FREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIAL_DISCOUNT_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_PERIOD_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_ACTIVE_SUBSCRIPTIONS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: -1
                    ),
                    CONNECT_COMMISSION_RATE = table.Column<decimal>(
                        type: "decimal(5,4)",
                        nullable: true
                    ),
                    CURRENT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STRIPE_PRODUCT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EDITIONS_EDITIONS_FALLBACK_EDITION_ID",
                        column: x => x.FALLBACK_EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_EDITIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                        column: x => x.EDITION_CATEGORY_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITION_CATEGORIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ONBOARDING_QUESTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EDITION_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    QUESTION_TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    MIN_SELECTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_SELECTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_REQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEPENDS_ON_QUESTION_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    DEPENDS_ON_ANSWER_VALUE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    HINT_EN = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    HINT_AR = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ONBOARDING_QUESTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ONBOARDING_QUESTIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                        column: x => x.EDITION_CATEGORY_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITION_CATEGORIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_FEATURE_OVERRIDES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATURE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_FEATURE_OVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_FEATURE_OVERRIDES_FEATURES_FEATURE_ID",
                        column: x => x.FEATURE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "FEATURES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAD_ACTIVITIES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUMMARY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    NOTE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ACTOR_ADMIN_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ACTOR_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    OCCURRED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAD_ACTIVITIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LEAD_ACTIVITIES_PLATFORM_LEADS_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAD_COMMUNICATION_LOGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BODY_HTML = table.Column<string>(
                        type: "CLOB",
                        maxLength: 100000,
                        nullable: false
                    ),
                    BODY_TEXT = table.Column<string>(
                        type: "CLOB",
                        maxLength: 8000,
                        nullable: false
                    ),
                    SENT_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SENT_BY_ADMIN_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RECIPIENT_EMAIL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RECIPIENT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    TEMPLATE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SENDER_ROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAD_COMMUNICATION_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LEAD_COMMUNICATION_LOGS_PLATFORM_LEADS_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PLAN_FEATURES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_FEATURE_DEFINITION_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PLAN_FEATURES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITIONS_TENANT_FEATURE_DEFINITION_ID",
                        column: x => x.TENANT_FEATURE_DEFINITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_FEATURE_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_PLAN_FEATURES_TENANT_PLANS_TENANT_PLAN_ID",
                        column: x => x.TENANT_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PLAN_PRICES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BILLING_CYCLE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PLAN_PRICES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PLAN_PRICES_TENANT_PLANS_TENANT_PLAN_ID",
                        column: x => x.TENANT_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PLAN_PROMOTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DISCOUNT_TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DISCOUNT_VALUE = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    MAX_REDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CURRENT_REDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTS_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MINIMUM_AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    APPLICABLE_CYCLES = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IS_AUTO_APPLIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_STACKABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PLAN_PROMOTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PLAN_PROMOTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                        column: x => x.TENANT_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_PLAN_VERSIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGE_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    FEATURE_VALUES_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PRICING_SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    PUBLISHED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ARCHIVED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PLAN_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PLAN_VERSIONS_TENANT_PLANS_TENANT_PLAN_ID",
                        column: x => x.TENANT_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITION_FEATURES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATURE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    DISPLAY_LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DISPLAY_LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_HIGHLIGHT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    HIGHLIGHT_ORDER = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 0
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITION_FEATURES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EDITION_FEATURES_EDITIONS_EDITION_ID",
                        column: x => x.EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EDITION_FEATURES_FEATURES_FEATURE_ID",
                        column: x => x.FEATURE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "FEATURES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITION_PRICES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BILLING_CYCLE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    STRIPE_PRICE_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITION_PRICES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EDITION_PRICES_EDITIONS_EDITION_ID",
                        column: x => x.EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITION_PROMOTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DISCOUNT_VALUE = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    DISCOUNT_CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DURATION_TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    DURATION_MONTHS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPLICABLE_CYCLE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PROMO_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    REQUIRES_CODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VALID_UNTIL = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAX_REDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CURRENT_REDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FIRST_TIME_ONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STRIPE_COUPON_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    STRIPE_PROMOTION_CODE_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    SYNC_STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    SYNC_ERROR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LAST_SYNCED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITION_PROMOTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EDITION_PROMOTIONS_EDITIONS_EDITION_ID",
                        column: x => x.EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EDITION_VERSIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGE_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ROLLOUT_STRATEGY = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SCHEDULED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANARY_PERCENTAGE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    FEATURE_VALUES_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    PRICING_SNAPSHOT_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 8000,
                        nullable: true
                    ),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EDITION_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EDITION_VERSIONS_EDITIONS_EDITION_ID",
                        column: x => x.EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RECOMMENDATION_RULES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    EDITION_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONDITION_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    RECOMMENDED_TIER_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    RECOMMENDED_EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCORE_BONUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON_EN = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    REASON_AR = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RECOMMENDATION_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RECOMMENDATION_RULES_EDITIONS_RECOMMENDED_EDITION_ID",
                        column: x => x.RECOMMENDED_EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_RECOMMENDATION_RULES_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                        column: x => x.EDITION_CATEGORY_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITION_CATEGORIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_SUBSCRIPTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIAL_ENDS_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRACE_PERIOD_ENDS_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    EXPIRY_BEHAVIOR = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DOWNGRADED_FROM_EDITION_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    DOWNGRADED_FROM_TYPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DOWNGRADED_FROM_END_DATE = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    DOWNGRADED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUSPENSION_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BASE_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ADJUSTMENT_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL_AMOUNT_USD = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    EXCHANGE_RATE_TO_USD = table.Column<decimal>(
                        type: "decimal(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                    IS_CUSTOM_PRICE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NEGOTIATED_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        nullable: true
                    ),
                    APPLIED_PROMOTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLIED_PROMO_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    APPLIED_PROMOTION_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PROMOTION_DISCOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    PAYMENT_GATEWAY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAY_CUSTOMER_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GATEWAY_SUBSCRIPTION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GATEWAY_CHECKOUT_SESSION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    PROMOTION_EXPIRES_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    REFUND_TYPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    REFUND_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    REFUNDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUND_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_SUBSCRIPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_DOWNGRADED_FROM_EDITION_ID",
                        column: x => x.DOWNGRADED_FROM_EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_EDITION_ID",
                        column: x => x.EDITION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ONBOARDING_ANSWER_OPTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ONBOARDING_QUESTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SUBLABEL_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SUBLABEL_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SIGNAL_WEIGHT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RELEVANCE_BOOST = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ONBOARDING_ANSWER_OPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTIONS_ONBOARDING_QUESTION_ID",
                        column: x => x.ONBOARDING_QUESTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "ONBOARDING_QUESTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OVERRIDE_COST_ADJUSTMENTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OVERRIDE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT_USD = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OVERRIDE_COST_ADJUSTMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OVERRIDE_COST_ADJUSTMENTS_TENANT_FEATURE_OVERRIDES_OVERRIDE_ID",
                        column: x => x.OVERRIDE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_FEATURE_OVERRIDES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "USER_SUBSCRIPTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_PLAN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIAL_ENDS_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_AUTO_RENEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXTERNAL_REF = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    TENANT_PLAN_VERSION_NUMBER = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: true
                    ),
                    PROMOTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROMOTION_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DISCOUNT_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ORIGINAL_PRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PAYMENT_METHOD = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EXTERNAL_PAYMENT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GRACE_PERIOD_ENDS_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    SUSPENDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_SELF_SERVICE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_SUBSCRIPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_SUBSCRIPTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                        column: x => x.TENANT_PLAN_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLANS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_USER_SUBSCRIPTIONS_TENANT_PLAN_PROMOTIONS_PROMOTION_ID",
                        column: x => x.PROMOTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_PLAN_PROMOTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GATEWAY_PRICE_MAPPINGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITION_PRICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    GATEWAY_PRODUCT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GATEWAY_PLAN_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GATEWAY_METADATA = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_VERIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GATEWAY_PRICE_MAPPINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GATEWAY_PRICE_MAPPINGS_EDITION_PRICES_EDITION_PRICE_ID",
                        column: x => x.EDITION_PRICE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITION_PRICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PROMOTION_REDEMPTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROMOTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EMAIL_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    REDEEMED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PROMOTION_REDEMPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PROMOTION_REDEMPTIONS_EDITION_PROMOTIONS_PROMOTION_ID",
                        column: x => x.PROMOTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "EDITION_PROMOTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "INVOICES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SEQUENCE_NUMBER = table
                        .Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    SUB_TOTAL = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    DISCOUNT_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TAX_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PAID_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    BILLING_CYCLE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    STRIPE_INVOICE_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    STRIPE_PAYMENT_INTENT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    PDF_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INVOICES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_INVOICES_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                        column: x => x.SUBSCRIPTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_SUBSCRIPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TRIAL_SNAPSHOTS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROLE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUB_TENANT_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USER_GROUP_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CAPTURED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRIAL_SNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TRIAL_SNAPSHOTS_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                        column: x => x.SUBSCRIPTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_SUBSCRIPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ANSWER_OPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEPENDS_ON_QUESTION_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    MATCH_VALUES_RAW = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    MATCH_MODE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ONBOARDING_ANSWER_OPTION_CONDITIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ONBOARDING_ANSWER_OPTION_CONDITIONS_ONBOARDING_ANSWER_OPTIONS_ANSWER_OPTION_ID",
                        column: x => x.ANSWER_OPTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "ONBOARDING_ANSWER_OPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLATFORM_COMMISSIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_STRIPE_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STRIPE_PAYMENT_INTENT_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    STRIPE_TRANSFER_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    STRIPE_CHARGE_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GROSS_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    COMMISSION_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    COMMISSION_RATE = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    NET_AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    COLLECTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDED_AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLATFORM_COMMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNTS_TENANT_STRIPE_ACCOUNT_ID",
                        column: x => x.TENANT_STRIPE_ACCOUNT_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "TENANT_STRIPE_ACCOUNTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_PLATFORM_COMMISSIONS_USER_SUBSCRIPTIONS_USER_SUBSCRIPTION_ID",
                        column: x => x.USER_SUBSCRIPTION_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "USER_SUBSCRIPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "INVOICE_LINE_ITEMS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNIT_PRICE = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INVOICE_LINE_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_INVOICE_LINE_ITEMS_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYMENT_TRANSACTIONS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    GATEWAY_TRANSACTION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    GATEWAY_CUSTOMER_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "NVARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    FAILURE_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    GATEWAY_RESPONSE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    PROCESSED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_TRANSACTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_TRANSACTIONS_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_ADMIN_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                column: "ADMIN_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_CADENCE",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                column: "CADENCE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_HEALTH_SCORE",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_SNAPSHOTS",
                column: "HEALTH_SCORE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_SNAPSHOTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_MONTH",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_SNAPSHOTS",
                column: "MONTH"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_SNAPSHOTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID_MONTH",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "MONTH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICE_ID_SEQUENCE",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                columns: new[] { "COMMISSION_INVOICE_ID", "SEQUENCE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_ORDER_ID",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "GATEWAY_ORDER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_TRANSACTION_ID",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "GATEWAY_TRANSACTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_IDEMPOTENCY_KEY",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "IDEMPOTENCY_KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_STATUS_CHARGE_STARTED_AT",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                columns: new[] { "STATUS", "CHARGE_STARTED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_INVOICES_INVOICE_NUMBER",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_INVOICES",
                column: "INVOICE_NUMBER",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_INVOICES_STATUS_NEXT_RETRY_AT",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_INVOICES",
                columns: new[] { "STATUS", "NEXT_RETRY_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_INVOICES_TENANT_ID_STATUS",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_INVOICES",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICE_ID",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_LEDGER_ENTRIES",
                column: "COMMISSION_INVOICE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_GATEWAY_TRANSACTION_ID",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_LEDGER_ENTRIES",
                column: "GATEWAY_TRANSACTION_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_STATUS",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_LEDGER_ENTRIES",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_TENANT_ID_STATUS",
                schema: "ENTITLEMENTS",
                table: "COMMISSION_LEDGER_ENTRIES",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONNECT_PLATFORM_SETTINGS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "CONNECT_PLATFORM_SETTINGS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_CATEGORIES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITION_CATEGORIES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_CATEGORIES_NAME",
                schema: "ENTITLEMENTS",
                table: "EDITION_CATEGORIES",
                column: "NAME",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_CATEGORIES_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "EDITION_CATEGORIES",
                column: "SORT_ORDER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_FEATURES_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_FEATURES",
                column: "EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_FEATURES_EDITION_ID_FEATURE_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_FEATURES",
                columns: new[] { "EDITION_ID", "FEATURE_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_FEATURES_FEATURE_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_FEATURES",
                column: "FEATURE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_FEATURES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITION_FEATURES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PRICES_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_PRICES",
                column: "EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PRICES_EDITION_ID_CURRENCY_BILLING_CYCLE",
                schema: "ENTITLEMENTS",
                table: "EDITION_PRICES",
                columns: new[] { "EDITION_ID", "CURRENCY", "BILLING_CYCLE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PRICES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITION_PRICES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                column: "EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_EDITION_ID_PROMO_CODE",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                columns: new[] { "EDITION_ID", "PROMO_CODE" },
                unique: true,
                filter: "\"PROMO_CODE\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_IS_ACTIVE",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                column: "IS_ACTIVE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_STRIPE_COUPON_ID",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                column: "STRIPE_COUPON_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_SYNC_STATUS",
                schema: "ENTITLEMENTS",
                table: "EDITION_PROMOTIONS",
                column: "SYNC_STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_VERSIONS_EDITION_ID_VERSION_NUMBER",
                schema: "ENTITLEMENTS",
                table: "EDITION_VERSIONS",
                columns: new[] { "EDITION_ID", "VERSION_NUMBER" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_VERSIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITION_VERSIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_VERSIONS_STATUS",
                schema: "ENTITLEMENTS",
                table: "EDITION_VERSIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_CREATED_BY_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "CREATED_BY_TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_EDITION_CATEGORY_ID",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "EDITION_CATEGORY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_FALLBACK_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "FALLBACK_EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_IS_RETIRED",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "IS_RETIRED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EDITIONS_NAME",
                schema: "ENTITLEMENTS",
                table: "EDITIONS",
                column: "NAME",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FEATURES_CATEGORY",
                schema: "ENTITLEMENTS",
                table: "FEATURES",
                column: "CATEGORY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FEATURES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "FEATURES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FEATURES_MODULE",
                schema: "ENTITLEMENTS",
                table: "FEATURES",
                column: "MODULE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FEATURES_NAME",
                schema: "ENTITLEMENTS",
                table: "FEATURES",
                column: "NAME",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                schema: "ENTITLEMENTS",
                table: "GATEWAY_PRICE_MAPPINGS",
                columns: new[] { "EDITION_PRICE_ID", "GATEWAY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "GATEWAY_PRICE_MAPPINGS",
                column: "GATEWAY_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PRODUCT_ID",
                schema: "ENTITLEMENTS",
                table: "GATEWAY_PRICE_MAPPINGS",
                column: "GATEWAY_PRODUCT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITLEMENTS_InboxMessages_ProcessedOn",
                schema: "ENTITLEMENTS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICE_LINE_ITEMS_INVOICE_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                column: "INVOICE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICE_LINE_ITEMS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_INVOICE_NUMBER",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "INVOICE_NUMBER",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_STATUS",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_STRIPE_INVOICE_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "STRIPE_INVOICE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_SUBSCRIPTION_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "SUBSCRIPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_INVOICES_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_ACTIVITIES_LEAD_ID_OCCURRED_AT",
                schema: "ENTITLEMENTS",
                table: "LEAD_ACTIVITIES",
                columns: new[] { "LEAD_ID", "OCCURRED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_LEAD_ID",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "LEAD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_AT",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "SENT_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_BY_ADMIN_ID",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "SENT_BY_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_ANSWER_OPTION_ID",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                column: "ANSWER_OPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_DEPENDS_ON_QUESTION_KEY",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                column: "DEPENDS_ON_QUESTION_KEY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTION_ID_VALUE",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTIONS",
                columns: new[] { "ONBOARDING_QUESTION_ID", "VALUE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_ANSWER_OPTIONS",
                column: "SORT_ORDER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_QUESTIONS_EDITION_CATEGORY_ID",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_QUESTIONS",
                column: "EDITION_CATEGORY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_QUESTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_QUESTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_QUESTIONS_KEY",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_QUESTIONS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ONBOARDING_QUESTIONS_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "ONBOARDING_QUESTIONS",
                column: "SORT_ORDER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_ALERTS_CREATED_AT",
                schema: "ENTITLEMENTS",
                table: "OPERATIONAL_ALERTS",
                column: "CREATED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_ALERTS_SEVERITY",
                schema: "ENTITLEMENTS",
                table: "OPERATIONAL_ALERTS",
                column: "SEVERITY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_ALERTS_STATUS",
                schema: "ENTITLEMENTS",
                table: "OPERATIONAL_ALERTS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_ALERTS_TYPE",
                schema: "ENTITLEMENTS",
                table: "OPERATIONAL_ALERTS",
                column: "TYPE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITLEMENTS_OutboxMessages_ProcessedOn",
                schema: "ENTITLEMENTS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OVERRIDE_COST_ADJUSTMENTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OVERRIDE_COST_ADJUSTMENTS_OVERRIDE_ID",
                schema: "ENTITLEMENTS",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                column: "OVERRIDE_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_GATEWAY_TRANSACTION_ID",
                schema: "ENTITLEMENTS",
                table: "PAYMENT_TRANSACTIONS",
                column: "GATEWAY_TRANSACTION_ID",
                unique: true,
                filter: "\"GATEWAY_TRANSACTION_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_INVOICE_ID",
                schema: "ENTITLEMENTS",
                table: "PAYMENT_TRANSACTIONS",
                column: "INVOICE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "PAYMENT_TRANSACTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_STATUS",
                schema: "ENTITLEMENTS",
                table: "PAYMENT_TRANSACTIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "PAYMENT_TRANSACTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMOB_EVENT_LOGS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "PAYMOB_EVENT_LOGS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMOB_EVENT_LOGS_PAYMOB_EVENT_ID",
                schema: "ENTITLEMENTS",
                table: "PAYMOB_EVENT_LOGS",
                column: "PAYMOB_EVENT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYMOB_EVENT_LOGS_STATUS_PROCESSED_AT",
                schema: "ENTITLEMENTS",
                table: "PAYMOB_EVENT_LOGS",
                columns: new[] { "STATUS", "PROCESSED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_CONTACT_EMAIL",
                schema: "ENTITLEMENTS",
                table: "PENDING_SIGNUP_SESSIONS",
                column: "CONTACT_EMAIL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "PENDING_SIGNUP_SESSIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_SESSION_ID",
                schema: "ENTITLEMENTS",
                table: "PENDING_SIGNUP_SESSIONS",
                column: "SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_STATUS_EXPIRES_AT_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "PENDING_SIGNUP_SESSIONS",
                columns: new[] { "STATUS", "EXPIRES_AT", "IS_DELETED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_STATUS_MODIFIED_AT_CREATED_AT",
                schema: "ENTITLEMENTS",
                table: "PENDING_SIGNUP_SESSIONS",
                columns: new[] { "STATUS", "MODIFIED_AT", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_STATUS",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_STRIPE_PAYMENT_INTENT_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "STRIPE_PAYMENT_INTENT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_ID_CREATED_AT",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                columns: new[] { "TENANT_ID", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNT_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "TENANT_STRIPE_ACCOUNT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_COMMISSIONS_USER_SUBSCRIPTION_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_COMMISSIONS",
                column: "USER_SUBSCRIPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_EMAIL",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "EMAIL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_EMAIL_COMPANY_NAME_REQUESTED_AT",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                columns: new[] { "EMAIL", "COMPANY_NAME", "REQUESTED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_PARENT_LEAD_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "PARENT_LEAD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_REQUESTED_AT",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "REQUESTED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_STATUS",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID",
                schema: "ENTITLEMENTS",
                table: "PROMOTION_REDEMPTIONS",
                column: "PROMOTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID_EMAIL_HASH",
                schema: "ENTITLEMENTS",
                table: "PROMOTION_REDEMPTIONS",
                columns: new[] { "PROMOTION_ID", "EMAIL_HASH" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROMOTION_REDEMPTIONS_REDEEMED_AT",
                schema: "ENTITLEMENTS",
                table: "PROMOTION_REDEMPTIONS",
                column: "REDEEMED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PROMOTION_REDEMPTIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "PROMOTION_REDEMPTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUOTA_COUNTERS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "QUOTA_COUNTERS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "QUOTA_COUNTERS",
                column: "POOL_ROOT_TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID_RESOURCE_TYPE_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "QUOTA_COUNTERS",
                columns: new[] { "POOL_ROOT_TENANT_ID", "RESOURCE_TYPE", "IS_DELETED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUOTA_COUNTERS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "QUOTA_COUNTERS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUOTA_COUNTERS_TENANT_ID_RESOURCE_TYPE",
                schema: "ENTITLEMENTS",
                table: "QUOTA_COUNTERS",
                columns: new[] { "TENANT_ID", "RESOURCE_TYPE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECOMMENDATION_RULES_EDITION_CATEGORY_ID",
                schema: "ENTITLEMENTS",
                table: "RECOMMENDATION_RULES",
                column: "EDITION_CATEGORY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECOMMENDATION_RULES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "RECOMMENDATION_RULES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECOMMENDATION_RULES_PRIORITY",
                schema: "ENTITLEMENTS",
                table: "RECOMMENDATION_RULES",
                column: "PRIORITY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECOMMENDATION_RULES_RECOMMENDED_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "RECOMMENDATION_RULES",
                column: "RECOMMENDED_EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_ORDER_ID",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "GATEWAY_ORDER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_STATUS_CHARGE_STARTED_AT",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                columns: new[] { "GATEWAY", "STATUS", "CHARGE_STARTED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_TRANSACTION_ID",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "GATEWAY_TRANSACTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_IDEMPOTENCY_KEY",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "IDEMPOTENCY_KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_SUBSCRIPTION_ID_BILLING_PERIOD_END_UTC",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                columns: new[] { "SUBSCRIPTION_ID", "BILLING_PERIOD_END_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_CONTENT_SETTINGS_KEY",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_CONTENT_SETTINGS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_CUSTOMER_LOGOS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_KEY",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_CUSTOMER_LOGOS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_CUSTOMER_LOGOS",
                column: "SORT_ORDER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_SESSION_ANSWERS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_SESSION_ANSWERS",
                column: "SIGNUP_SESSION_REF"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF_QUESTION_KEY",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_SESSION_ANSWERS",
                columns: new[] { "SIGNUP_SESSION_REF", "QUESTION_KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_TRUST_MARKS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_TRUST_MARKS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_TRUST_MARKS_KEY",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_TRUST_MARKS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_TRUST_MARKS_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_TRUST_MARKS",
                column: "SORT_ORDER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_WELCOME_CONTENTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_WELCOME_CONTENTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_WELCOME_CONTENTS_KEY",
                schema: "ENTITLEMENTS",
                table: "SIGNUP_WELCOME_CONTENTS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_STRIPE_EVENT_LOGS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "STRIPE_EVENT_LOGS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STRIPE_EVENT_LOGS_STATUS_PROCESSED_AT",
                schema: "ENTITLEMENTS",
                table: "STRIPE_EVENT_LOGS",
                columns: new[] { "STATUS", "PROCESSED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STRIPE_EVENT_LOGS_STRIPE_EVENT_ID",
                schema: "ENTITLEMENTS",
                table: "STRIPE_EVENT_LOGS",
                column: "STRIPE_EVENT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_DEFINITIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_DEFINITIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID_KEY",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_DEFINITIONS",
                columns: new[] { "TENANT_ID", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_FEATURE_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_OVERRIDES",
                column: "FEATURE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_OVERRIDES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_OVERRIDES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID_FEATURE_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_FEATURE_OVERRIDES",
                columns: new[] { "TENANT_ID", "FEATURE_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                schema: "ENTITLEMENTS",
                table: "TENANT_PAYMENT_GATEWAYS",
                columns: new[] { "TENANT_ID", "GATEWAY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITION_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_FEATURES",
                column: "TENANT_FEATURE_DEFINITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_FEATURES",
                column: "TENANT_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID_TENANT_FEATURE_DEFINITION_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_FEATURES",
                columns: new[] { "TENANT_PLAN_ID", "TENANT_FEATURE_DEFINITION_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PRICES",
                column: "TENANT_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID_CURRENCY_BILLING_CYCLE",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PRICES",
                columns: new[] { "TENANT_PLAN_ID", "CURRENCY", "BILLING_CYCLE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PROMOTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PROMOTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID_CODE",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PROMOTIONS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_PROMOTIONS",
                column: "TENANT_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_VERSIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_VERSIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_VERSIONS_STATUS",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_VERSIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_VERSIONS",
                column: "TENANT_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID_VERSION_NUMBER",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLAN_VERSIONS",
                columns: new[] { "TENANT_PLAN_ID", "VERSION_NUMBER" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_FALLBACK_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "FALLBACK_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_IS_ACTIVE",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "IS_ACTIVE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_IS_PUBLIC",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "IS_PUBLIC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_STATUS",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_TENANT_ID_NAME",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                columns: new[] { "TENANT_ID", "NAME" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PLANS_TENANT_ID_SORT_ORDER",
                schema: "ENTITLEMENTS",
                table: "TENANT_PLANS",
                columns: new[] { "TENANT_ID", "SORT_ORDER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_STRIPE_ACCOUNTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_ONBOARDING_STATUS",
                schema: "ENTITLEMENTS",
                table: "TENANT_STRIPE_ACCOUNTS",
                column: "ONBOARDING_STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_STRIPE_ACCOUNT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_STRIPE_ACCOUNTS",
                column: "STRIPE_ACCOUNT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_STRIPE_ACCOUNTS",
                column: "TENANT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_DOWNGRADED_FROM_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "DOWNGRADED_FROM_EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_EDITION_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "EDITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_GATEWAY_SUBSCRIPTION_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "GATEWAY_SUBSCRIPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_GRACE_PERIOD_ENDS_AT",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "GRACE_PERIOD_ENDS_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID_TYPE_STATUS",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                columns: new[] { "TENANT_ID", "TYPE", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TRIAL_ENDS_AT",
                schema: "ENTITLEMENTS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "TRIAL_ENDS_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TRIAL_NOTIFICATIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "TRIAL_NOTIFICATIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TRIAL_NOTIFICATIONS_SUBSCRIPTION_ID_STAGE",
                schema: "ENTITLEMENTS",
                table: "TRIAL_NOTIFICATIONS",
                columns: new[] { "SUBSCRIPTION_ID", "STAGE" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TRIAL_NOTIFICATIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "TRIAL_NOTIFICATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TRIAL_SNAPSHOTS_SUBSCRIPTION_ID",
                schema: "ENTITLEMENTS",
                table: "TRIAL_SNAPSHOTS",
                column: "SUBSCRIPTION_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_EXPIRES_AT",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_IS_DELETED",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_PROMOTION_ID",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "PROMOTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_STATUS",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_TENANT_PLAN_ID",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "TENANT_PLAN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_TRIAL_ENDS_AT",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "TRIAL_ENDS_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_USER_ID",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_SUBSCRIPTIONS_USER_ID_TENANT_ID_STATUS",
                schema: "ENTITLEMENTS",
                table: "USER_SUBSCRIPTIONS",
                columns: new[] { "USER_ID", "TENANT_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ANALYTICS_REPORT_PREFERENCES",
                schema: "ENTITLEMENTS"
            );

            migrationBuilder.DropTable(name: "ANALYTICS_SNAPSHOTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "COMMISSION_CHARGE_ATTEMPTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "COMMISSION_LEDGER_ENTRIES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "CONNECT_PLATFORM_SETTINGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "DUNNING_NOTIFICATIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITION_FEATURES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITION_VERSIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "GATEWAY_PRICE_MAPPINGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "INVOICE_LINE_ITEMS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "LEAD_ACTIVITIES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "LEAD_COMMUNICATION_LOGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(
                name: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                schema: "ENTITLEMENTS"
            );

            migrationBuilder.DropTable(name: "OPERATIONAL_ALERTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "OVERRIDE_COST_ADJUSTMENTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PAYMENT_TRANSACTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PAYMOB_EVENT_LOGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PENDING_SIGNUP_SESSIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PLATFORM_COMMISSIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PROMOTION_REDEMPTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "QUOTA_COUNTERS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "RECOMMENDATION_RULES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "RECURRING_BILLING_ATTEMPTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "SIGNUP_CONTENT_SETTINGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "SIGNUP_CUSTOMER_LOGOS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "SIGNUP_SESSION_ANSWERS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "SIGNUP_TRUST_MARKS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "SIGNUP_WELCOME_CONTENTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "STRIPE_EVENT_LOGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PAYMENT_GATEWAYS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PLAN_FEATURES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PLAN_PRICES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PLAN_VERSIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TRIAL_NOTIFICATIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TRIAL_SNAPSHOTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "COMMISSION_INVOICES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITION_PRICES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PLATFORM_LEADS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "ONBOARDING_ANSWER_OPTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_FEATURE_OVERRIDES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "INVOICES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_STRIPE_ACCOUNTS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "USER_SUBSCRIPTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITION_PROMOTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_FEATURE_DEFINITIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "ONBOARDING_QUESTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "FEATURES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_SUBSCRIPTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PLAN_PROMOTIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITIONS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "TENANT_PLANS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "EDITION_CATEGORIES", schema: "ENTITLEMENTS");
        }
    }
}
