using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "IDENTITY");

            migrationBuilder.CreateTable(
                name: "AUDIT_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    HTTP_METHOD = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    ENDPOINT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ENTITY_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ENTITY_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    OLD_VALUES = table.Column<string>(type: "CLOB", nullable: true),
                    NEW_VALUES = table.Column<string>(type: "CLOB", nullable: true),
                    CHANGED_PROPERTIES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERNAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IS_ADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IP_ADDRESS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    USER_AGENT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CORRELATION_ID = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATION_MS = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    IS_SUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(type: "CLOB", nullable: true),
                    TIMESTAMP = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    METADATA = table.Column<string>(type: "CLOB", nullable: true),
                    MODULE_TAG = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "IDENTITY",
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
                name: "LOGIN_THEMES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LONG_DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    AUTHOR_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VERSION = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TARGET_INDUSTRY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TAGS_JSON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PREVIEW_IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PREVIEW_DARK_IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    THUMBNAIL_IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SCREENSHOTS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ACCENT_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    THEME_DATA_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    THEME_SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_FREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRICING_TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    MIN_TIER_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ALSO_BUYABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRICE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    PRICE_CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_FEATURED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    FEATURED_UNTIL = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_NEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LIKE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USAGE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMPATIBLE_LAYOUTS = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    HAS_DARK_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HAS_ACCESSIBILITY_PRESET = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    HAS_CONTENT_BLOCKS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PUBLISHED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEPRECATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEPRECATION_NOTICE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    REPLACED_BY_SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_LOGIN_THEMES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "NOTIFICATION_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANNEL = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CATEGORY = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    QUIET_HOURS_START = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: true
                    ),
                    QUIET_HOURS_END = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATION_PREFERENCES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictApplications",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationType = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ClientId = table.Column<string>(
                        type: "NVARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ClientSecret = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    ClientType = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConcurrencyToken = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConsentType = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    JsonWebKeySet = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Permissions = table.Column<string>(type: "NCLOB", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    RedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Requirements = table.Column<string>(type: "NCLOB", nullable: true),
                    Settings = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictScopes",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ConcurrencyToken = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Description = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Descriptions = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Name = table.Column<string>(
                        type: "NVARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Resources = table.Column<string>(type: "NCLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY",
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
                name: "PERMISSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ACTION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DEFAULT_SCOPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    REQUIRED_MODULE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    REQUIRED_FEATURE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PLATFORM_ONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PERMISSIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SIGNUP_SESSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REF = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    EDITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BILLING_CYCLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENCY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULT_LOCALE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_CHECKOUT_SESSION_ID = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(8)",
                        rowVersion: true,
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
                    table.PrimaryKey("PK_SIGNUP_SESSIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SYSTEM_SETTINGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEFAULT_THEME_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LAYOUT_CATALOG_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SLOT_REGISTRY_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LOGIN_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SLOT_CONFIG_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 10000,
                        nullable: true
                    ),
                    DRAFT_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DEFAULT_COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DEFAULT_LOGO_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DEFAULT_FAVICON_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DEFAULT_LOGIN_HEADLINE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DEFAULT_LOGIN_SUBTITLE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DEFAULT_PRIMARY_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    DEFAULT_SECONDARY_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    DEFAULT_TERMS_OF_SERVICE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DEFAULT_PRIVACY_POLICY_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DASHBOARD_THEME_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DRAFT_DASHBOARD_THEME_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    SETTINGS_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_SYSTEM_SETTINGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PARENT_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    HIERARCHY_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HIERARCHY_PATH = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ADDRESS = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    COUNTRY_CODE = table.Column<string>(
                        type: "VARCHAR2(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    TIME_ZONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EDITION_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    EDITION_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_SUSPENDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SUSPENSION_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SUSPENSION_REASON = table.Column<string>(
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
                    table.PrimaryKey("PK_TENANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTS_TENANTS_PARENT_TENANT_ID",
                        column: x => x.PARENT_TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "USER_NOTIFICATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    BODY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    CATEGORY = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_READ = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    READ_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACTION_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    METADATA_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_NOTIFICATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "WORKSPACES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ICON = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: true
                    ),
                    IS_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: true
                    ),
                    COLOR_HUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLOR_CHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
                    TYPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Admin"
                    ),
                    CONTEXT_SCOPE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Both"
                    ),
                    FEATURE_FLAG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    HOME_ROUTE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PLATFORM_HOME_ROUTE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    REQUIRED_PERMISSION = table.Column<string>(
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
                    table.PrimaryKey("PK_WORKSPACES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "LOGIN_THEME_PURCHASES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURCHASED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAID_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    TRANSACTION_REF = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PURCHASED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_REFUNDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_LOGIN_THEME_PURCHASES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LOGIN_THEME_PURCHASES_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictAuthorizations",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Scopes = table.Column<string>(type: "NCLOB", nullable: true),
                    Status = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "NVARCHAR2(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRST_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LAST_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PHONE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    USERNAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PASSWORD_HASH = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SUPER_ADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PROTECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_LAST_SUPER_ADMIN_IN_TENANT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    DEACTIVATION_REASON = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    IS_ACCOUNT_ACTIVATED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    MUST_CHANGE_PASSWORD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ACCOUNT_SETUP_TOKEN_HASH = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ACCOUNT_SETUP_TOKEN_EXPIRY = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    MAGIC_LINK_TOKEN_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    MAGIC_LINK_TOKEN_EXPIRY = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    PASSWORD_RESET_TOKEN_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    PASSWORD_RESET_TOKEN_EXPIRY = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    LAST_LOGIN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILED_LOGIN_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUT_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PASSWORD_LAST_CHANGED = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    PROFILE_IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    USERNAME_LAST_CHANGED = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    IS_TWO_FACTOR_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    TWO_FACTOR_SECRET = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    BACKUP_CODES_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    LAST_TWO_FACTOR_CODE_USED = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LAST_TWO_FACTOR_CODE_USED_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    ADMIN_SETTINGS_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 10000,
                        nullable: true
                    ),
                    IS_PROCESSING_RESTRICTED = table.Column<bool>(
                        type: "NUMBER(1)",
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
                    table.PrimaryKey("PK_ADMINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DASHBOARD_PRESETS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SLUG = table.Column<string>(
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
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    THEME_DATA_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 50000,
                        nullable: true
                    ),
                    ACCENT_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PREVIEW_IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TAGS_JSON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_DASHBOARD_PRESETS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DASHBOARD_PRESETS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "IDENTITY_PROVIDERS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    SLUG = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PROTOCOL = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AUTHORITY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    AUTHORIZATION_ENDPOINT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TOKEN_ENDPOINT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    USER_INFORMATION_ENDPOINT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CLIENT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    CLIENT_SECRET_ENCRYPTED = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SCOPES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    REDIRECT_URI = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SAML_IDP_ENTITY_ID = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SAML_SSO_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SAML_CERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
                    CLAIM_MAPPING_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ENABLED_FOR_ADMINS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENABLED_FOR_USERS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ICON_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    BUTTON_COLOR = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    BUTTON_LABEL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_IDENTITY_PROVIDERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_IDENTITY_PROVIDERS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "O_AUTH_APPLICATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPLAY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CLIENT_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CLIENT_SECRET_HASH = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CLIENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    REDIRECT_URIS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    POST_LOGOUT_REDIRECT_URIS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    ALLOWED_SCOPES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ALLOWED_GRANT_TYPES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    PROTOCOL = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SAML_SP_ENTITY_ID = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SAML_ACS_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SAML_SP_CERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
                    REQUIRE_CONSENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIRE_PKCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGO_URI = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ACCESS_TOKEN_LIFETIME_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    REFRESH_TOKEN_LIFETIME_DAYS = table.Column<int>(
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
                    table.PrimaryKey("PK_O_AUTH_APPLICATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_O_AUTH_APPLICATIONS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ROLES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    DESCRIPTION_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PERMISSION_LOCKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_TENANT_SUPER_ADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DEFAULT_ROLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_DOMAIN",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOMAIN = table.Column<string>(
                        type: "VARCHAR2(253)",
                        maxLength: 253,
                        nullable: false
                    ),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VERIFICATION_TOKEN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VERIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REDIRECT_TO = table.Column<string>(
                        type: "VARCHAR2(253)",
                        maxLength: 253,
                        nullable: true
                    ),
                    REDIRECT_STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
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
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_DOMAIN", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_DOMAIN_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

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
                    table.PrimaryKey("PK_TENANT_PERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_PERMISSIONS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_SETTINGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VENUE_OPERATOR_SCOPE_MODE = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    MAX_ADMINS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_ROLES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_SUB_TENANTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORD_MIN_LENGTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORD_REQUIRE_UPPERCASE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    PASSWORD_REQUIRE_NUMBER = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    PASSWORD_REQUIRE_SPECIAL = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    PASSWORD_EXPIRY_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    LOGIN_LOCKOUT_THRESHOLD = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    LOGIN_LOCKOUT_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUIRE2_F_A = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    AUDIT_RETENTION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AUDIT_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGO_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PRIMARY_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SECONDARY_COLOR = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    FAVICON_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LOGIN_HEADLINE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LOGIN_SUBTITLE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IDENTITY_PROVIDER_MODE = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    LOGIN_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DASHBOARD_THEME_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    DRAFT_DASHBOARD_THEME_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    ALLOWED_LAYOUTS_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 5000,
                        nullable: true
                    ),
                    ALLOW_ADMIN_THEME_OVERRIDE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    ALLOWED_ADMIN_SETTINGS_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 5000,
                        nullable: true
                    ),
                    DRAFT_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 20000,
                        nullable: true
                    ),
                    LOGIN_TEXT_OVERRIDES_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 10000,
                        nullable: true
                    ),
                    CUSTOM_FEATURES_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 5000,
                        nullable: true
                    ),
                    SLOT_CONFIG_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 10000,
                        nullable: true
                    ),
                    AUTH_PAGES_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 15000,
                        nullable: true
                    ),
                    DRAFT_AUTH_PAGES_BRANDING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 15000,
                        nullable: true
                    ),
                    TERMS_OF_SERVICE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PRIVACY_POLICY_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SETTINGS_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SAFE_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TENANT_SETTINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_SETTINGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "USER_GROUPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_USER_GROUPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUPS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "USERS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRST_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LAST_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    MIDDLE_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    BIRTH_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    NATIONAL_ID = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    GENDER = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    IMAGE_PATH = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    COUNTRY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    GOVERNMENT = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    CITY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PHONE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    USERNAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PASSWORD_HASH = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    PROVIDERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_EMAIL_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PHONE_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_LOGIN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILED_LOGIN_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUT_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TWO_FACTOR_SECRET = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IS_TWO_FACTOR_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    BACKUP_CODES_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    LAST_TWO_FACTOR_CODE_USED = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LAST_TWO_FACTOR_CODE_USED_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    IS_PROCESSING_RESTRICTED = table.Column<bool>(
                        type: "NUMBER(1)",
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
                    table.PrimaryKey("PK_USERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MENU_ITEMS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    HREF = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ICON = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PARENT_MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    TENANT_SCOPE_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    REQUIRES_PLATFORM_CONTEXT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    REQUIRES_TENANT_CONTEXT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    FEATURE_FLAG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_SYSTEM = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: true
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
                    table.PrimaryKey("PK_MENU_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MENU_ITEMS_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                        column: x => x.PARENT_MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_MENU_ITEMS_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictTokens",
                schema: "IDENTITY",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    AuthorizationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ExpirationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Payload = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    RedemptionDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ReferenceId = table.Column<string>(
                        type: "NVARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "NVARCHAR2(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "NVARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalSchema: "IDENTITY",
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_PASSKEYS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREDENTIAL_ID = table.Column<string>(
                        type: "VARCHAR2(1024)",
                        maxLength: 1024,
                        nullable: false
                    ),
                    PUBLIC_KEY = table.Column<string>(
                        type: "VARCHAR2(2048)",
                        maxLength: 2048,
                        nullable: false
                    ),
                    SIGNATURE_COUNTER = table.Column<long>(type: "NUMBER(10)", nullable: false),
                    AAGUID = table.Column<string>(
                        type: "VARCHAR2(36)",
                        maxLength: 36,
                        nullable: true
                    ),
                    DEVICE_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ATTESTATION_TYPE = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    TRANSPORTS = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DISCOVERABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_PASSKEYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_PASSKEYS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_WORKSPACE_PINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORKSPACE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PINNED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_WORKSPACE_PINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_WORKSPACE_PINS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID",
                        column: x => x.WORKSPACE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_KIND = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    TARGET_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    GRANTED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_OPERATIONAL_SCOPE_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_OPERATIONAL_SCOPE_GRANTS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "QR_LOGIN_SESSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_TOKEN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    INITIATOR_IP = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    INITIATOR_USER_AGENT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    APPROVED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPROVED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCESS_TOKEN = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    REFRESH_TOKEN_VALUE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    TOKEN_EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_QR_LOGIN_SESSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_QR_LOGIN_SESSIONS_ADMINS_APPROVED_BY_ADMIN_ID",
                        column: x => x.APPROVED_BY_ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "SCOPE_GRANTS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_SCOPE_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_SCOPE_GRANTS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "SETTINGS_AUDIT_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CHANGED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGE_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PREVIOUS_VALUE_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    NEW_VALUE_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_SETTINGS_AUDIT_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SETTINGS_AUDIT_LOGS_ADMINS_CHANGED_BY_ADMIN_ID",
                        column: x => x.CHANGED_BY_ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_SETTINGS_AUDIT_LOGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_MEMBERSHIPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MEMBER_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EFFECTIVE_ROLE_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    GRANTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_TENANT_MEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_MEMBERSHIPS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_MEMBERSHIPS_TENANTS_MEMBER_TENANT_ID",
                        column: x => x.MEMBER_TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_THEME_FAVORITES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FAVORITED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_TENANT_THEME_FAVORITES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "THEME_APPLY_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    THEME_SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    APPLIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PREVIOUS_THEME_SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    WAS_PUBLISHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MERGE_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_THEME_APPLY_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "WEB_AUTHN_CHALLENGES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHALLENGE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CEREMONY_TYPE = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_USED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ORIGIN = table.Column<string>(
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
                    table.PrimaryKey("PK_WEB_AUTHN_CHALLENGES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WEB_AUTHN_CHALLENGES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_ROLES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INHERIT_TO_CHILDREN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ASSIGNED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ADMIN_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_ROLES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_ROLES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_ROLES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ROLE_PERMISSIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE_OVERRIDE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    RESTRICTED_FIELDS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_ROLE_PERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_PERMISSIONS_PERMISSIONS_PERMISSION_ID",
                        column: x => x.PERMISSION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ROLE_PERMISSIONS_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_USER_GROUPS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_USER_GROUPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_USER_GROUPS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ADMIN_USER_GROUPS_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "USER_GROUP_RESTRICTIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION_CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    RESTRICTED_FIELDS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_USER_GROUP_RESTRICTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_RESTRICTIONS_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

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
                    table.PrimaryKey("PK_USER_GROUP_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_GROUP_ROLES_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_USER_GROUP_ROLES_USER_GROUPS_USER_GROUP_ID",
                        column: x => x.USER_GROUP_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USER_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DEVICE_REGISTRATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEVICE_IDENTIFIER = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DEVICE_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    PLATFORM = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    PUSH_TOKEN = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    REGISTERED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_SEEN_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_DEVICE_REGISTRATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DEVICE_REGISTRATIONS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_DEVICE_REGISTRATIONS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROVIDER_NAME = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PROVIDER_KEY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DISPLAY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    IDENTITY_PROVIDER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_EXTERNAL_LOGINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_IDENTITY_PROVIDERS_IDENTITY_PROVIDER_ID",
                        column: x => x.IDENTITY_PROVIDER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "IDENTITY_PROVIDERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OTP_CODES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    PURPOSE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_USED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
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
                    table.PrimaryKey("PK_OTP_CODES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OTP_CODES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_OTP_CODES_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "REFRESH_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IMPERSONATOR_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TOKEN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REPLACED_BY_TOKEN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    REVOKED_REASON = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DEVICE_INFO = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IP_ADDRESS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    STAY_SIGNED_IN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_REFRESH_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_REFRESH_TOKENS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_REFRESH_TOKENS_USERS_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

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
                    table.PrimaryKey("PK_ROLE_MENU_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_MENU_ITEMS_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_ROLE_MENU_ITEMS_ROLES_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "TENANT_MENU_OVERRIDES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NAME_EN_OVERRIDE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NAME_AR_OVERRIDE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ORDER_OVERRIDE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PARENT_MENU_ITEM_ID_OVERRIDE = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    IS_HIDDEN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TENANT_MENU_OVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_MENU_OVERRIDES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PASSKEYS_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                column: "CREDENTIAL_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_ADMIN_ID_ROLE_ID_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                columns: new[] { "ADMIN_ID", "ROLE_ID", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_ROLE_ID",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                column: "ROLE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_ROLES_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_ROLES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_USER_GROUPS_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_USER_GROUPS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_USER_GROUPS_ADMIN_ID_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "ADMIN_USER_GROUPS",
                columns: new[] { "ADMIN_ID", "USER_GROUP_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_USER_GROUPS_IS_DELETED",
                schema: "IDENTITY",
                table: "ADMIN_USER_GROUPS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_USER_GROUPS_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "ADMIN_USER_GROUPS",
                column: "USER_GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_PINS",
                columns: new[] { "ADMIN_ID", "TENANT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_PINS",
                columns: new[] { "ADMIN_ID", "TENANT_ID", "WORKSPACE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WORKSPACE_PINS_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "ADMIN_WORKSPACE_PINS",
                column: "WORKSPACE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ACCOUNT_SETUP_TOKEN_HASH",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "ACCOUNT_SETUP_TOKEN_HASH"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_EMAIL",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "EMAIL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_IS_ACTIVE",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "IS_ACTIVE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_IS_DELETED",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_MAGIC_LINK_TOKEN_HASH",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "MAGIC_LINK_TOKEN_HASH"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_PASSWORD_RESET_TOKEN_HASH",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "PASSWORD_RESET_TOKEN_HASH"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANT_ID_EMAIL",
                schema: "IDENTITY",
                table: "ADMINS",
                columns: new[] { "TENANT_ID", "EMAIL" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "ADMINS",
                columns: new[] { "TENANT_ID", "IS_ACTIVE", "IS_DELETED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_USERNAME",
                schema: "IDENTITY",
                table: "ADMINS",
                column: "USERNAME",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_CORRELATION_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "CORRELATION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_ENDPOINT_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "ENDPOINT", "TIMESTAMP" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "EVENT_TYPE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EVENT_TYPE_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "EVENT_TYPE", "TIMESTAMP" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TENANT_ID_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "TIMESTAMP" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_TIMESTAMP",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "TIMESTAMP"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_USER_ID",
                schema: "IDENTITY",
                table: "AUDIT_LOGS",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_CATEGORY",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "CATEGORY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_IS_DELETED",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_IS_SYSTEM",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "IS_SYSTEM"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_SLUG",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "SLUG",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID_IS_DELETED_IS_ACTIVE",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                columns: new[] { "TENANT_ID", "IS_DELETED", "IS_ACTIVE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_ADMIN_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_DEVICE_IDENTIFIER",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "DEVICE_IDENTIFIER",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVICE_REGISTRATIONS_USER_ID",
                schema: "IDENTITY",
                table: "DEVICE_REGISTRATIONS",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_ADMIN_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_IDENTITY_PROVIDER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "IDENTITY_PROVIDER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_PROVIDER_NAME_PROVIDER_KEY",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                columns: new[] { "PROVIDER_NAME", "PROVIDER_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_ADMINS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "ENABLED_FOR_ADMINS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_ENABLED_FOR_USERS",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "ENABLED_FOR_USERS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_SLUG_TENANT_ID",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                columns: new[] { "SLUG", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_PROVIDERS_TENANT_ID",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_InboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                column: "LOGIN_THEME_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                columns: new[] { "TENANT_ID", "LOGIN_THEME_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_CATEGORY",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "CATEGORY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_ACTIVE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_LIKE_COUNT",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                columns: new[] { "IS_ACTIVE", "LIKE_COUNT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_USAGE_COUNT",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                columns: new[] { "IS_ACTIVE", "USAGE_COUNT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_FEATURED",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_FEATURED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_NEW",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_NEW"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_MIN_TIER_LEVEL",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "MIN_TIER_LEVEL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_PRICING_TYPE",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "PRICING_TYPE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_SLUG",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "SLUG",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_TARGET_INDUSTRY",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "TARGET_INDUSTRY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_IS_DELETED",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_PARENT_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "PARENT_MENU_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_SLUG",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "SLUG",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_MENU_ITEMS_WORKSPACE_ID",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                column: "WORKSPACE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_PREFERENCES_USER_ID_CHANNEL_CATEGORY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                columns: new[] { "USER_ID", "CHANNEL", "CATEGORY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_O_AUTH_APPLICATIONS_CLIENT_ID",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS",
                column: "CLIENT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_O_AUTH_APPLICATIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictApplications_ClientId",
                schema: "IDENTITY",
                table: "OpenIddictApplications",
                column: "ClientId",
                unique: true,
                filter: "\"ClientId\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
                schema: "IDENTITY",
                table: "OpenIddictAuthorizations",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictScopes_Name",
                schema: "IDENTITY",
                table: "OpenIddictScopes",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_AuthorizationId",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                column: "AuthorizationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ReferenceId",
                schema: "IDENTITY",
                table: "OpenIddictTokens",
                column: "ReferenceId",
                unique: true,
                filter: "\"ReferenceId\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_ADMIN_ID_TENANT_ID_TARGET_KIND_TARGET_ID_IS_REVOKED",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                columns: new[] { "ADMIN_ID", "TENANT_ID", "TARGET_KIND", "TARGET_ID", "IS_REVOKED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPERATIONAL_SCOPE_GRANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "OPERATIONAL_SCOPE_GRANTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_ADMIN_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_EMAIL_PURPOSE_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OTP_CODES",
                columns: new[] { "EMAIL", "PURPOSE", "EXPIRES_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OTP_CODES_USER_ID",
                schema: "IDENTITY",
                table: "OTP_CODES",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITY_OutboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_CATEGORY",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "CATEGORY"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIRED_FEATURE",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "REQUIRED_FEATURE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIRED_MODULE",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                column: "REQUIRED_MODULE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_RESOURCE_ACTION",
                schema: "IDENTITY",
                table: "PERMISSIONS",
                columns: new[] { "RESOURCE", "ACTION" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_APPROVED_BY_ADMIN_ID",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "APPROVED_BY_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_SESSION_TOKEN",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "SESSION_TOKEN",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_QR_LOGIN_SESSIONS_STATUS",
                schema: "IDENTITY",
                table: "QR_LOGIN_SESSIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_ADMIN_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_TOKEN",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "TOKEN",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_REFRESH_TOKENS_USER_ID",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                column: "USER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                column: "MENU_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                column: "ROLE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_MENU_ITEMS_ROLE_ID_MENU_ITEM_ID",
                schema: "IDENTITY",
                table: "ROLE_MENU_ITEMS",
                columns: new[] { "ROLE_ID", "MENU_ITEM_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                column: "PERMISSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_PERMISSIONS_ROLE_ID_PERMISSION_ID",
                schema: "IDENTITY",
                table: "ROLE_PERMISSIONS",
                columns: new[] { "ROLE_ID", "PERMISSION_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANT_ID",
                schema: "IDENTITY",
                table: "ROLES",
                columns: new[] { "CODE", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANT_ID",
                schema: "IDENTITY",
                table: "ROLES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANT_ID_IS_DELETED",
                schema: "IDENTITY",
                table: "ROLES",
                columns: new[] { "TENANT_ID", "IS_DELETED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_ADMIN_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_ADMIN_ID_PERMISSION_ID_IS_REVOKED",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                columns: new[] { "ADMIN_ID", "PERMISSION_ID", "IS_REVOKED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SCOPE_GRANTS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "SCOPE_GRANTS",
                column: "PERMISSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_ADMIN_ID",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                column: "CHANGED_BY_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_CHANGED_AT",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "CHANGED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGS_AUDIT_LOGS_TENANT_ID_VERSION_NUMBER",
                schema: "IDENTITY",
                table: "SETTINGS_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "VERSION_NUMBER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_ACTIVE_CHECKOUT_SESSION_ID",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "ACTIVE_CHECKOUT_SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_REF",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "REF",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_STATUS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                columns: new[] { "STATUS", "EXPIRES_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUP_SESSIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAIN_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                column: "DOMAIN",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID_IS_PRIMARY",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                columns: new[] { "TENANT_ID", "IS_PRIMARY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_ADMIN_ID_MEMBER_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                columns: new[] { "ADMIN_ID", "MEMBER_TENANT_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_EXPIRES_AT",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_IS_DELETED",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MEMBERSHIPS_MEMBER_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MEMBERSHIPS",
                column: "MEMBER_TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_MENU_ITEM_ID_TENANT_ID_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                columns: new[] { "MENU_ITEM_ID", "TENANT_ID", "ADMIN_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"ADMIN_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_SCOPE",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "SCOPE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_PERMISSION_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                column: "PERMISSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_PERMISSIONS_TENANT_ID_PERMISSION_ID",
                schema: "IDENTITY",
                table: "TENANT_PERMISSIONS",
                columns: new[] { "TENANT_ID", "PERMISSION_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_SETTINGS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                column: "TENANT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                columns: new[] { "ADMIN_ID", "LOGIN_THEME_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "LOGIN_THEME_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_CODE",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "CODE",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_HIERARCHY_PATH",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "HIERARCHY_PATH"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED_HIERARCHY_PATH",
                schema: "IDENTITY",
                table: "TENANTS",
                columns: new[] { "IS_DELETED", "HIERARCHY_PATH" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_IS_DELETED_PARENT_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANTS",
                columns: new[] { "IS_DELETED", "PARENT_TENANT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_PARENT_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "PARENT_TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_ADMIN_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "LOGIN_THEME_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID_APPLIED_AT",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                columns: new[] { "TENANT_ID", "APPLIED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_THEME_SLUG",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "THEME_SLUG"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUP_RESTRICTIONS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_RESTRICTIONS_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_RESTRICTIONS",
                column: "USER_GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_ROLE_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "ROLE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                column: "USER_GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUP_ROLES_USER_GROUP_ID_ROLE_ID",
                schema: "IDENTITY",
                table: "USER_GROUP_ROLES",
                columns: new[] { "USER_GROUP_ID", "ROLE_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_IS_ACTIVE",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "IS_ACTIVE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_IS_DELETED",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_TENANT_ID",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_GROUPS_TENANT_ID_CODE",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_NOTIFICATIONS_CREATED_AT",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                column: "CREATED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USER_NOTIFICATIONS_USER_ID_IS_READ_CREATED_AT",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                columns: new[] { "USER_ID", "IS_READ", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_EMAIL",
                schema: "IDENTITY",
                table: "USERS",
                column: "EMAIL",
                unique: true,
                filter: "\"EMAIL\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_PHONE_NUMBER",
                schema: "IDENTITY",
                table: "USERS",
                column: "PHONE_NUMBER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANT_ID",
                schema: "IDENTITY",
                table: "USERS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                schema: "IDENTITY",
                table: "USERS",
                columns: new[] { "TENANT_ID", "IS_ACTIVE", "IS_DELETED" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USERNAME",
                schema: "IDENTITY",
                table: "USERS",
                column: "USERNAME",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_ADMIN_ID_CEREMONY_TYPE",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                columns: new[] { "ADMIN_ID", "CEREMONY_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_EXPIRES_AT",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_IS_DELETED",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "IS_DELETED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_IS_ENABLED",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "IS_ENABLED"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_KEY",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_SORT_ORDER",
                schema: "IDENTITY",
                table: "WORKSPACES",
                column: "SORT_ORDER"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ADMIN_PASSKEYS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMIN_ROLES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMIN_USER_GROUPS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMIN_WORKSPACE_PINS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "AUDIT_LOGS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "DASHBOARD_PRESETS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "DEVICE_REGISTRATIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "EXTERNAL_LOGINS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "LOGIN_THEME_PURCHASES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "NOTIFICATION_PREFERENCES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "O_AUTH_APPLICATIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OpenIddictScopes", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OpenIddictTokens", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OPERATIONAL_SCOPE_GRANTS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OTP_CODES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "QR_LOGIN_SESSIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "REFRESH_TOKENS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ROLE_MENU_ITEMS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ROLE_PERMISSIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "SCOPE_GRANTS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "SETTINGS_AUDIT_LOGS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "SIGNUP_SESSIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "SYSTEM_SETTINGS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_DOMAIN", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_MEMBERSHIPS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_MENU_OVERRIDES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_PERMISSIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_SETTINGS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANT_THEME_FAVORITES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "THEME_APPLY_LOGS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "USER_GROUP_RESTRICTIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "USER_GROUP_ROLES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "USER_NOTIFICATIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "WEB_AUTHN_CHALLENGES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "IDENTITY_PROVIDERS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OpenIddictAuthorizations", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "USERS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "MENU_ITEMS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "PERMISSIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "LOGIN_THEMES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ROLES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "USER_GROUPS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMINS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "OpenIddictApplications", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "WORKSPACES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "TENANTS", schema: "IDENTITY");
        }
    }
}
