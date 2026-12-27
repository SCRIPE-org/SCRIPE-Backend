using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "IDENTITY");

            migrationBuilder.CreateTable(
                name: "AUDIT_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENT_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    HTTP_METHOD = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ENTITY_TYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ENTITY_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    OLD_VALUES = table.Column<string>(type: "CLOB", nullable: true),
                    NEW_VALUES = table.Column<string>(type: "CLOB", nullable: true),
                    CHANGED_PROPERTIES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    IS_OPERATIONAL_USER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IP_ADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    USER_AGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CORRELATION_ID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATION_MS = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    IS_SUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(type: "CLOB", nullable: true),
                    TIMESTAMP = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    METADATA = table.Column<string>(type: "CLOB", nullable: true),
                    MODULE_TAG = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_LOGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    OPERATION = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "IDENTITY",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                });

            migrationBuilder.CreateTable(
                name: "NOTIFICATION_DISPATCHES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPATCH_KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TARGET_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_TYPE = table.Column<string>(type: "NVARCHAR2(24)", maxLength: 24, nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(24)", maxLength: 24, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(24)", maxLength: 24, nullable: false),
                    IN_APP_DISPATCHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMAIL_DISPATCHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    USER_NOTIFICATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTEMPT_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_ATTEMPT_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DISPATCHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_ERROR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATION_DISPATCHES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "NOTIFICATION_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANNEL = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    QUIET_HOURS_START = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true),
                    QUIET_HOURS_END = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATION_PREFERENCES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictApplications",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ClientId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ClientSecret = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    ClientType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ConsentType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    JsonWebKeySet = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Permissions = table.Column<string>(type: "NCLOB", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    RedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Requirements = table.Column<string>(type: "NCLOB", nullable: true),
                    Settings = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictScopes",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Descriptions = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Name = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Resources = table.Column<string>(type: "NCLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PASSWORD_HISTORIES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRINCIPAL_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PRINCIPAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PASSWORD_HASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PASSWORD_HISTORIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PASSWORD_RESET_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NORMALIZED_EMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    TOKEN_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PURPOSE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    SCOPED_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOWED_TENANT_IDS_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    SOURCE_CREDENTIAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TARGET_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INITIATED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    FAILED_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    IS_CONSUMED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    CONSUMED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PASSWORD_RESET_TOKENS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PERMISSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ACTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULT_SCOPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    REQUIRED_MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    REQUIRED_FEATURE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PLATFORM_ONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PERMISSIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SIGNUP_SESSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REF = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BILLING_CYCLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENCY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULT_LOCALE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_CHECKOUT_SESSION_ID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUP_SESSIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SYSTEM_SETTINGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEFAULT_THEME_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LAYOUT_CATALOG_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SLOT_REGISTRY_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LOGIN_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SLOT_CONFIG_JSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    DRAFT_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DEFAULT_COMPANY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEFAULT_LOGO_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULT_FAVICON_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULT_LOGIN_HEADLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEFAULT_LOGIN_SUBTITLE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULT_PRIMARY_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    DEFAULT_SECONDARY_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    DEFAULT_TERMS_OF_SERVICE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULT_PRIVACY_POLICY_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DASHBOARD_THEME_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DRAFT_DASHBOARD_THEME_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SETTINGS_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SYSTEM_SETTINGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TENANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    KIND = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false, defaultValue: "Customer"),
                    PARENT_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    HIERARCHY_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HIERARCHY_PATH = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ADDRESS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    COUNTRY_CODE = table.Column<string>(type: "VARCHAR2(2)", maxLength: 2, nullable: true),
                    TIME_ZONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EDITION_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    EDITION_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_SUSPENDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SUSPENSION_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SUSPENSION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTS_TENANTS_PARENT_TENANT_ID",
                        column: x => x.PARENT_TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USER_NOTIFICATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    BODY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    TITLE_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    TITLE_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    BODY_EN = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    BODY_AR = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    IS_READ = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    READ_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACTION_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    METADATA_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_NOTIFICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WORKSPACES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ICON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    IS_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    COLOR_HUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLOR_CHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false, defaultValue: "User"),
                    CONTEXT_SCOPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false, defaultValue: "Both"),
                    FEATURE_FLAG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    HOME_ROUTE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PLATFORM_HOME_ROUTE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REQUIRED_PERMISSION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WORKSPACES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictAuthorizations",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Scopes = table.Column<string>(type: "NCLOB", nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Subject = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    Type = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LAST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    MIDDLE_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    BIRTH_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    NATIONAL_ID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GENDER = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    IMAGE_PATH = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    COUNTRY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    GOVERNMENT = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    CITY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PHONE_NUMBER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PASSWORD_HASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PROVIDERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_EMAIL_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PHONE_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_LOGIN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILED_LOGIN_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUT_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TWO_FACTOR_SECRET = table.Column<string>(type: "VARCHAR2(512)", maxLength: 512, nullable: true),
                    IS_TWO_FACTOR_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    BACKUP_CODES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    LAST_TWO_FACTOR_CODE_USED = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LAST_TWO_FACTOR_CODE_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_PROCESSING_RESTRICTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACCOUNT_ACTIVATED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    MUST_CHANGE_PASSWORD = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    PASSWORD_LAST_CHANGED = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCOUNT_SETUP_TOKEN_HASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ACCOUNT_SETUP_TOKEN_EXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_ACCOUNTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_ACCOUNTS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IDENTITY_PROVIDERS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PROTOCOL = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AUTHORITY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    AUTHORIZATION_ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TOKEN_ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USER_INFORMATION_ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLIENT_ID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CLIENT_SECRET_ENCRYPTED = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCOPES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    REDIRECT_URI = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAML_IDP_ENTITY_ID = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAML_SSO_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAML_CERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
                    CLAIM_MAPPING_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    ENABLED_FOR_OPERATIONAL_USERS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENABLED_FOR_CUSTOMER_ACCOUNTS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRUST_IDP_MFA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ICON_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    BUTTON_COLOR = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    BUTTON_LABEL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDENTITY_PROVIDERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_IDENTITY_PROVIDERS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "O_AUTH_APPLICATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CLIENT_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CLIENT_SECRET_HASH = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLIENT_TYPE = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    REDIRECT_URIS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    POST_LOGOUT_REDIRECT_URIS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ALLOWED_SCOPES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ALLOWED_GRANT_TYPES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROTOCOL = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SAML_SP_ENTITY_ID = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAML_ACS_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAML_SP_CERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
                    REQUIRE_CONSENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIRE_PKCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGO_URI = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ACCESS_TOKEN_LIFETIME_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REFRESH_TOKEN_LIFETIME_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_O_AUTH_APPLICATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_O_AUTH_APPLICATIONS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PERMISSION_LOCKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_TENANT_SUPER_USER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DEFAULT_ROLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULT_LANDING_TARGET = table.Column<string>(type: "VARCHAR2(128)", unicode: false, maxLength: 128, nullable: true),
                    IS_LANDING_ENFORCED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TENANT_DOMAINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOMAIN = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VERIFICATION_TOKEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VERIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVALIDATION_FAILURE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    LAST_REVALIDATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVALIDATION_FAILED_SINCE_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REDIRECT_TO = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: true),
                    REDIRECT_STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_DOMAINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_DOMAINS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANT_PERMISSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNED_BY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_PERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANT_PERMISSIONS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANT_SETTINGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VENUE_OPERATOR_SCOPE_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_USERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_ROLES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_SUB_TENANTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORD_MIN_LENGTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORD_REQUIRE_UPPERCASE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORD_REQUIRE_LOWERCASE = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    PASSWORD_REQUIRE_NUMBER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORD_REQUIRE_SPECIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORD_HISTORY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 5),
                    CHECK_BREACHED_PASSWORDS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORD_EXPIRY_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    LOGIN_LOCKOUT_THRESHOLD = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOGIN_LOCKOUT_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUIRE2_F_A = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    AUDIT_RETENTION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AUDIT_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGO_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PRIMARY_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    COMPANY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    SECONDARY_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    FAVICON_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    LOGIN_HEADLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    LOGIN_SUBTITLE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IDENTITY_PROVIDER_MODE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    AUTHENTICATION_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    ALLOW_OWNER_BREAK_GLASS_LOCAL_LOGIN = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    LOGIN_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DASHBOARD_THEME_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DRAFT_DASHBOARD_THEME_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    ALLOWED_LAYOUTS_JSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    ALLOW_USER_THEME_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWED_USER_SETTINGS_JSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    DRAFT_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LOGIN_TEXT_OVERRIDES_JSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    CUSTOM_FEATURES_JSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    SLOT_CONFIG_JSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    AUTH_PAGES_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 15000, nullable: true),
                    DRAFT_AUTH_PAGES_BRANDING_JSON = table.Column<string>(type: "CLOB", maxLength: 15000, nullable: true),
                    TERMS_OF_SERVICE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PRIVACY_POLICY_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SETTINGS_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SAFE_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    OVERVIEW_LAYOUT_JSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    DEFAULT_THEME_MODE = table.Column<string>(type: "VARCHAR2(16)", unicode: false, maxLength: 16, nullable: true),
                    DEFAULT_LANGUAGE = table.Column<string>(type: "VARCHAR2(16)", unicode: false, maxLength: 16, nullable: true),
                    DEFAULT_SIDEBAR_COLLAPSED = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    ALLOW_USER_PREFERENCE_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    ALLOWED_USER_PREFERENCE_PATHS_JSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_SETTINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_SETTINGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_GROUPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_GROUPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUPS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LAST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PHONE_NUMBER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PASSWORD_HASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SUPER_USER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PROTECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_LAST_SUPER_USER_IN_TENANT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DEACTIVATION_REASON = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IS_ACCOUNT_ACTIVATED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    MUST_CHANGE_PASSWORD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ACCOUNT_SETUP_TOKEN_HASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ACCOUNT_SETUP_TOKEN_EXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    MAGIC_LINK_TOKEN_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    MAGIC_LINK_TOKEN_EXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PASSWORD_RESET_TOKEN_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    PASSWORD_RESET_TOKEN_EXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_LOGIN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILED_LOGIN_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUT_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PASSWORD_LAST_CHANGED = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PROFILE_IMAGE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USERNAME_LAST_CHANGED = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_TWO_FACTOR_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    TWO_FACTOR_SECRET = table.Column<string>(type: "VARCHAR2(512)", maxLength: 512, nullable: true),
                    BACKUP_CODES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    LAST_TWO_FACTOR_CODE_USED = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LAST_TWO_FACTOR_CODE_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REQUIRE_MFA_RE_ENROLLMENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    USER_SETTINGS_JSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    STAFF_CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    BIO = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CLUB_AFFILIATION = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    ACTIVE_BRANCH_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    IS_AVAILABLE_FOR_OPERATIONS = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    IS_PROCESSING_RESTRICTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "MENU_ITEMS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    HREF = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ICON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PARENT_MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TENANT_SCOPE_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    REQUIRES_PLATFORM_CONTEXT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIRES_TENANT_CONTEXT = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    FEATURE_FLAG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MENU_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MENU_ITEMS_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                        column: x => x.PARENT_MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MENU_ITEMS_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictTokens",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    AuthorizationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ExpirationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Payload = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    RedemptionDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ReferenceId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Subject = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    Type = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ROLE_PERMISSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE_OVERRIDE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    RECORD_SCOPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    RESTRICTED_FIELDS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_PERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLE_PERMISSIONS_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_GROUP_RESTRICTIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    RESTRICTED_FIELDS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_GROUP_RESTRICTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_RESTRICTIONS_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_GROUP_ROLES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_GROUP_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_ROLES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_ROLES_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DEVICE_REGISTRATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOMER_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEVICE_IDENTIFIER = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DEVICE_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PLATFORM = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    PUSH_TOKEN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    REGISTERED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_SEEN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DEVICE_REGISTRATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                        column: x => x.CUSTOMER_ACCOUNT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "CUSTOMER_ACCOUNTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOMER_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROVIDER_NAME = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PROVIDER_KEY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IDENTITY_PROVIDER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EXTERNAL_LOGINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                        column: x => x.CUSTOMER_ACCOUNT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "CUSTOMER_ACCOUNTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_IDENTITY_PROVIDERS_IDENTITY_PROVIDER_ID",
                        column: x => x.IDENTITY_PROVIDER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "IDENTITY_PROVIDERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_KIND = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    TARGET_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OPERATIONAL_SCOPE_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OTP_CODES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    PURPOSE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_USED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OTP_CODES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OTP_CODES_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                        column: x => x.CUSTOMER_ACCOUNT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "CUSTOMER_ACCOUNTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OTP_CODES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PERSONAL_ACCESS_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TOKEN_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    TOKEN_PREFIX = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    SCOPES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ALLOWED_CIDRS_JSON = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_USED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_REASON = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: true),
                    LAST_USED_IP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PERSONAL_ACCESS_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PERSONAL_ACCESS_TOKENS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QR_LOGIN_SESSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_TOKEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    INITIATOR_IP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    INITIATOR_USER_AGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    APPROVED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPROVED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCESS_TOKEN = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    REFRESH_TOKEN_VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TOKEN_EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QR_LOGIN_SESSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_QR_LOGIN_SESSIONS_USERS_APPROVED_BY_USER_ID",
                        column: x => x.APPROVED_BY_USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "REFRESH_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IMPERSONATOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TOKEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ABSOLUTE_EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REPLACED_BY_TOKEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REVOKED_REASON = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEVICE_INFO = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IP_ADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    STAY_SIGNED_IN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REFRESH_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_REFRESH_TOKENS_CUSTOMER_ACCOUNTS_CUSTOMER_ACCOUNT_ID",
                        column: x => x.CUSTOMER_ACCOUNT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "CUSTOMER_ACCOUNTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SCOPE_GRANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    RECORD_SCOPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    DELEGATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SCOPE_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SCOPE_GRANTS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SCOPE_GRANTS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SETTINGS_AUDIT_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CHANGED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGE_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PREVIOUS_VALUE_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    NEW_VALUE_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SETTINGS_AUDIT_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SETTINGS_AUDIT_LOGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SETTINGS_AUDIT_LOGS_USERS_CHANGED_BY_USER_ID",
                        column: x => x.CHANGED_BY_USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "TENANT_MEMBERSHIPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MEMBER_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EFFECTIVE_ROLE_CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_MEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_MEMBERSHIPS_TENANTS_MEMBER_TENANT_ID",
                        column: x => x.MEMBER_TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANT_MEMBERSHIPS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_DELEGATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRINCIPAL_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DELEGATION_TYPE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    GRANTED_SCOPES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    JUSTIFICATION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    STARTS_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_DELEGATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_DELEGATIONS_USERS_PRINCIPAL_USER_ID",
                        column: x => x.PRINCIPAL_USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_GROUP_MEMBERSHIPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_GROUP_MEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_MEMBERSHIPS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_MEMBERSHIPS_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_PASSKEYS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREDENTIAL_ID = table.Column<string>(type: "VARCHAR2(1024)", maxLength: 1024, nullable: false),
                    PUBLIC_KEY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    SIGNATURE_COUNTER = table.Column<long>(type: "NUMBER(10)", nullable: false),
                    AAGUID = table.Column<string>(type: "VARCHAR2(36)", maxLength: 36, nullable: true),
                    DEVICE_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ATTESTATION_TYPE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    TRANSPORTS = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DISCOVERABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ATTACHMENT_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    DEVICE_TYPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    IS_BACKED_UP = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    USER_HANDLE = table.Column<byte[]>(type: "RAW(256)", maxLength: 256, nullable: true),
                    RP_ID = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: true),
                    REGISTRATION_ORIGIN = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_PASSKEYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_PASSKEYS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 5),
                    THEME_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    ACCENT_HUE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    INTERFACE_DENSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    PRIVACY_BLUR_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REDUCED_MOTION_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HIGH_CONTRAST_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    FONT_SIZE_SCALE = table.Column<string>(type: "VARCHAR2(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "medium"),
                    SIDEBAR_COLLAPSED_BY_DEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    ARIA_VERBOSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    TYPOGRAPHY_SCALE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LANGUAGE_CODE = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    OPERATING_TIMEZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    NUMERAL_SYSTEM = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    CALENDAR_SYSTEM = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    FIRST_DAY_OF_WEEK = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    TOAST_POSITION = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "top-right"),
                    NOTIFICATION_MATRIX_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    LAUNCHPAD_HOTKEYS_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SAVED_PRESETS_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    STARTUP_PREFERENCES_JSON = table.Column<string>(type: "VARCHAR2(4000)", unicode: false, maxLength: 4000, nullable: true, defaultValue: "{}"),
                    RECORD_DISPLAY_PREFERENCES_JSON = table.Column<string>(type: "VARCHAR2(4000)", unicode: false, maxLength: 4000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_PREFERENCES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_PREFERENCES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_ROLES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INHERIT_TO_CHILDREN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ASSIGNED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_ROLES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_USER_ROLES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USER_ROLES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_SECURITY_PROFILES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOWED_CIDRS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    SUPPORT_VERIFICATION_PIN = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: true),
                    SUPPORT_PIN_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUCCESSION_CUSTODIAN_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_SECURITY_PROFILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_SECURITY_PROFILES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_WORKSPACE_PINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PINNED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_WORKSPACE_PINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_WORKSPACE_PINS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_USER_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WEB_AUTHN_CHALLENGES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHALLENGE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CEREMONY_TYPE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_USED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ORIGIN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    RP_ID = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: true),
                    CHALLENGE_TOKEN = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    OPTIONS_JSON = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WEB_AUTHN_CHALLENGES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WEB_AUTHN_CHALLENGES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLE_MENU_ITEMS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_VISIBLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_MENU_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_MENU_ITEMS_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLE_MENU_ITEMS_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLE_WORKSPACE_ENTRY_POLICIES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_ENFORCED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_WORKSPACE_ENTRY_POLICIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLE_WORKSPACE_ENTRY_POLICIES_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "USER_WORKSPACE_ENTRY_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTEXT_KEY = table.Column<string>(type: "VARCHAR2(64)", unicode: false, maxLength: 64, nullable: false),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_WORKSPACE_ENTRY_PREFERENCES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_WORKSPACE_ENTRY_PREFERENCES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_USER_WORKSPACE_ENTRY_PREFERENCES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_USER_WORKSPACE_ENTRY_PREFERENCES_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_CORRELATION_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "CORRELATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_ENDPOINT_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "ENDPOINT", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "EVENT_TYPE");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "EVENT_TYPE", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_USER_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_EMAIL",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "EMAIL",
                unique: true,
                filter: "\"EMAIL\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_IS_DELETED",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_PHONE_NUMBER",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "PHONE_NUMBER");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_TENANT_ID",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                columns: new[] { "TENANT_ID", "IS_ACTIVE", "IS_DELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_ACCOUNTS_USERNAME",
                schema: "IDENTITY",
                table: "CUSTOMER_ACCOUNTS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                columns: new[] { "TENANT_ID", "DEVICE_IDENTIFIER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "CUSTOMER_ACCOUNT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "CUSTOMER_ACCOUNT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_IDENTITY_PROVIDER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "IDENTITY_PROVIDER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_PROVIDER_NAME_PROVIDER_KEY",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                columns: new[] { "PROVIDER_NAME", "PROVIDER_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "IDENTITY",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "IDENTITY",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_CUSTOMER_ACCOUNTS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "ENABLED_FOR_CUSTOMER_ACCOUNTS");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_OPERATIONAL_USERS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "ENABLED_FOR_OPERATIONAL_USERS");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_SLUG_TENANT_ID",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                columns: new[] { "SLUG", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_TENANT_ID",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_InboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_IS_DELETED",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "PARENT_MENU_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_SLUG",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "WORKSPACE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_SCOPE_TENANT_ID_DISPATCH_KEY_TARGET_USER_ID",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                columns: new[] { "SCOPE_TENANT_ID", "DISPATCH_KEY", "TARGET_USER_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_STATUS_LAST_ATTEMPT_AT_UTC",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                columns: new[] { "STATUS", "LAST_ATTEMPT_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_TENANT_ID",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_PREFERENCES_USER_ID_CHANNEL_CATEGORY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                columns: new[] { "USER_ID", "CHANNEL", "CATEGORY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_O_AUTH_APPLICATIONS_CLIENT_ID",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS",
                column: "CLIENT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_O_AUTH_APPLICATIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictApplications_ClientId",
                schema: "IDENTITY",
                table: "OpenIddictApplications",
                column: "ClientId",
                unique: true,
                filter: "\"ClientId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
                schema: "IDENTITY",
                table: "OpenIddictAuthorizations",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictScopes_Name",
                schema: "IDENTITY",
                table: "OpenIddictScopes",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_AuthorizationId",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                column: "AuthorizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ReferenceId",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                column: "ReferenceId",
                unique: true,
                filter: "\"ReferenceId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_USER_ID_TENANT_ID_TARGET_KIND_TARGET_ID_IS_REVOKED",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                columns: new[] { "USER_ID", "TENANT_ID", "TARGET_KIND", "TARGET_ID", "IS_REVOKED" });

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "CUSTOMER_ACCOUNT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_EMAIL_PURPOSE_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OTP_CODES",
                columns: new[] { "EMAIL", "PURPOSE", "EXPIRES_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_OutboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_PwdHist_Principal_RecAt",
                schema: "IDENTITY",
                table: "PASSWORD_HISTORIES",
                columns: new[] { "PRINCIPAL_TYPE", "PRINCIPAL_ID", "RECORDED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Email_State",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                columns: new[] { "NORMALIZED_EMAIL", "PURPOSE", "IS_CONSUMED", "EXPIRES_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Expires",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Hash",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                column: "TOKEN_HASH",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_TargetUser",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                columns: new[] { "TARGET_USER_ID", "PURPOSE", "IS_CONSUMED", "EXPIRES_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_CATEGORY",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIRED_FEATURE",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "REQUIRED_FEATURE");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIRED_MODULE",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "REQUIRED_MODULE");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_RESOURCE_ACTION",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                columns: new[] { "RESOURCE", "ACTION" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TENANT_ID",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TOKEN_HASH",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TOKEN_HASH",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_USER_ID",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_APPROVED_BY_USER_ID",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "APPROVED_BY_USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_SESSION_TOKEN",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "SESSION_TOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_STATUS",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_CUSTOMER_ACCOUNT_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "CUSTOMER_ACCOUNT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_TOKEN",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "TOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                column: "MENU_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                columns: new[] { "ROLE_ID", "MENU_ITEM_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                column: "PERMISSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_ROLE_ID_PERMISSION_ID",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                columns: new[] { "ROLE_ID", "PERMISSION_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_DEL",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_MENU",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "MENU_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_ROLE",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_WS_ENTRY_WS",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                column: "WORKSPACE_ID");

            migrationBuilder.CreateIndex(
                name: "UX_ROLE_WS_ENTRY_POL",
                schema: "IDENTITY",
                table: "ROLE_WORKSPACE_ENTRY_POLICIES",
                columns: new[] { "ROLE_ID", "WORKSPACE_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANT_ID",
                schema: "IDENTITY",
                table: "ROLES",
                columns: new[] { "CODE", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANT_ID",
                schema: "IDENTITY",
                table: "ROLES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANT_ID_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLES",
                columns: new[] { "TENANT_ID", "IS_DELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_DELEGATION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "DELEGATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "PERMISSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_USER_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_USER_ID_PERMISSION_ID_IS_REVOKED",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                columns: new[] { "USER_ID", "PERMISSION_ID", "IS_REVOKED" });

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_USER_ID",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                column: "CHANGED_BY_USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_CHANGED_AT",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "CHANGED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_VERSION_NUMBER",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "VERSION_NUMBER" });

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_ACTIVE_CHECKOUT_SESSION_ID",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "ACTIVE_CHECKOUT_SESSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_REF",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "REF",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_STATUS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                columns: new[] { "STATUS", "EXPIRES_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAINS_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                column: "DOMAIN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAINS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAINS_TENANT_ID_IS_PRIMARY",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                columns: new[] { "TENANT_ID", "IS_PRIMARY" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_IS_DELETED",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_MEMBER_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "MEMBER_TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_USER_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_USER_ID_MEMBER_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                columns: new[] { "USER_ID", "MEMBER_TENANT_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                column: "PERMISSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID_PERMISSION_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                columns: new[] { "TENANT_ID", "PERMISSION_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SETTINGS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                column: "TENANT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_CODE",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "CODE",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_HIERARCHY_PATH",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "HIERARCHY_PATH");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED_HIERARCHY_PATH",
                schema: "IDENTITY",
                table: "TENANTS",
                columns: new[] { "IS_DELETED", "HIERARCHY_PATH" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED_PARENT_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANTS",
                columns: new[] { "IS_DELETED", "PARENT_TENANT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_KIND",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "KIND");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_PARENT_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "PARENT_TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_DELEGATIONS_DELEGATE_USER_ID",
                schema: "IDENTITY",
                table: "USER_DELEGATIONS",
                column: "DELEGATE_USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_DELEGATIONS_PRINCIPAL_USER_ID",
                schema: "IDENTITY",
                table: "USER_DELEGATIONS",
                column: "PRINCIPAL_USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_DELEGATIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_DELEGATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_MEMBERSHIPS_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUP_MEMBERSHIPS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_MEMBERSHIPS_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_MEMBERSHIPS",
                column: "USER_GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_MEMBERSHIPS_USER_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_MEMBERSHIPS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_MEMBERSHIPS_USER_ID_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_MEMBERSHIPS",
                columns: new[] { "USER_ID", "USER_GROUP_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUP_RESTRICTIONS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_RESTRICTIONS",
                column: "USER_GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_ROLE_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "USER_GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID_ROLE_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                columns: new[] { "USER_GROUP_ID", "ROLE_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_IS_ACTIVE",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "IS_ACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_TENANT_ID_CODE",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USER_NOTIFICATIONS_CREATED_AT",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                column: "CREATED_AT");

            migrationBuilder.CreateIndex(
                name: "IX_USER_NOTIFICATIONS_USER_ID_IS_READ_CREATED_AT",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                columns: new[] { "USER_ID", "IS_READ", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_USER_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "USER_PASSKEYS",
                column: "CREDENTIAL_ID");

            // Deleted passkeys release their credential IDs. Oracle omits null expression keys.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IDENTITY\".\"IX_USER_PASSKEYS_ACTIVE_CREDENTIAL_ID\" ON \"IDENTITY\".\"USER_PASSKEYS\" (CASE WHEN \"IS_DELETED\" = 0 THEN \"CREDENTIAL_ID\" END)"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_passkeys_tenant_id",
                schema: "IDENTITY",
                table: "USER_PASSKEYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_PASSKEYS_USER_ID",
                schema: "IDENTITY",
                table: "USER_PASSKEYS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_PREFERENCES_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_PREFERENCES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_PREFERENCES_USER_ID",
                schema: "IDENTITY",
                table: "USER_PREFERENCES",
                column: "USER_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "USER_ROLES",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_ROLES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_ROLE_ID",
                schema: "IDENTITY",
                table: "USER_ROLES",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_ROLES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_USER_ID",
                schema: "IDENTITY",
                table: "USER_ROLES",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_USER_ID_ROLE_ID_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_ROLES",
                columns: new[] { "USER_ID", "ROLE_ID", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USER_SECURITY_PROFILES_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_SECURITY_PROFILES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_SECURITY_PROFILES_USER_ID",
                schema: "IDENTITY",
                table: "USER_SECURITY_PROFILES",
                column: "USER_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USR_WS_ENTRY_DEL",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_ENTRY_PREFERENCES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USR_WS_ENTRY_MENU",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_ENTRY_PREFERENCES",
                column: "MENU_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USR_WS_ENTRY_USR_CTX",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_ENTRY_PREFERENCES",
                columns: new[] { "USER_ID", "CONTEXT_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_USR_WS_ENTRY_WS",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_ENTRY_PREFERENCES",
                column: "WORKSPACE_ID");

            migrationBuilder.CreateIndex(
                name: "UX_USER_WS_ENTRY_PREF",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_ENTRY_PREFERENCES",
                columns: new[] { "USER_ID", "CONTEXT_KEY", "WORKSPACE_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USER_WORKSPACE_PINS_USER_ID_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_PINS",
                columns: new[] { "USER_ID", "TENANT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_USER_WORKSPACE_PINS_USER_ID_TENANT_ID_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_PINS",
                columns: new[] { "USER_ID", "TENANT_ID", "WORKSPACE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USER_WORKSPACE_PINS_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "USER_WORKSPACE_PINS",
                column: "WORKSPACE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_ACCOUNT_SETUP_TOKEN_HASH",
                schema: "IDENTITY",
                table: "USERS",
                column: "ACCOUNT_SETUP_TOKEN_HASH");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_EMAIL",
                schema: "IDENTITY",
                table: "USERS",
                column: "EMAIL");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_IS_ACTIVE",
                schema: "IDENTITY",
                table: "USERS",
                column: "IS_ACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_MAGIC_LINK_TOKEN_HASH",
                schema: "IDENTITY",
                table: "USERS",
                column: "MAGIC_LINK_TOKEN_HASH");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_PASSWORD_RESET_TOKEN_HASH",
                schema: "IDENTITY",
                table: "USERS",
                column: "PASSWORD_RESET_TOKEN_HASH");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANT_ID",
                schema: "IDENTITY",
                table: "USERS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANT_ID_EMAIL",
                schema: "IDENTITY",
                table: "USERS",
                columns: new[] { "TENANT_ID", "EMAIL" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                columns: new[] { "TENANT_ID", "IS_ACTIVE", "IS_DELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USERNAME",
                schema: "IDENTITY",
                table: "USERS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_CEREMONY_TYPE",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                columns: new[] { "CHALLENGE", "CEREMONY_TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_TOKEN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                column: "CHALLENGE_TOKEN");

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                column: "EXPIRES_AT");

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_USER_ID_CEREMONY_TYPE",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                columns: new[] { "USER_ID", "CEREMONY_TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_IS_DELETED",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_IS_ENABLED",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "IS_ENABLED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_KEY",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_SORT_ORDER",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "SORT_ORDER");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AUDIT_LOGS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "DEVICE_REGISTRATIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "NOTIFICATION_DISPATCHES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "NOTIFICATION_PREFERENCES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "O_AUTH_APPLICATIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OpenIddictScopes",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OpenIddictTokens",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OTP_CODES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "PASSWORD_HISTORIES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "PASSWORD_RESET_TOKENS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "PERSONAL_ACCESS_TOKENS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "QR_LOGIN_SESSIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "REFRESH_TOKENS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "ROLE_MENU_ITEMS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "ROLE_PERMISSIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "ROLE_WORKSPACE_ENTRY_POLICIES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "SCOPE_GRANTS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "SETTINGS_AUDIT_LOGS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "SIGNUP_SESSIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "SYSTEM_SETTINGS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_DOMAINS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_MEMBERSHIPS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_PERMISSIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_SETTINGS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_DELEGATIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_GROUP_MEMBERSHIPS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_GROUP_RESTRICTIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_GROUP_ROLES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_NOTIFICATIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_PASSKEYS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_PREFERENCES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_ROLES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_SECURITY_PROFILES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_WORKSPACE_ENTRY_PREFERENCES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_WORKSPACE_PINS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "WEB_AUTHN_CHALLENGES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "IDENTITY_PROVIDERS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OpenIddictAuthorizations",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "CUSTOMER_ACCOUNTS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "PERMISSIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USER_GROUPS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "ROLES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "MENU_ITEMS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USERS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OpenIddictApplications",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "WORKSPACES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANTS",
                schema: "IDENTITY");
        }
    }
}
