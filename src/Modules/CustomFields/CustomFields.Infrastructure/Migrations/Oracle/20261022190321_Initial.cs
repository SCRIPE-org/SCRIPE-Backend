using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "CUSTOMFIELDS");

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TENANT_KEY_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTOR_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    IP_ADDRESS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    USER_AGENT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    TIMESTAMP = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    FROM_PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FROM_TENANT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_TENANT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROCESSED_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FAILED_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_MIGRATION_SESSIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ACTIVE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENCRYPTED_TENANT_SECRET = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROVIDER_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXTERNAL_KEY_ARN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    LAST_ROTATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_ROTATED_BY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(2000)", nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELDS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_GLOBALLY_AVAILABLE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                        nullable: true
                    ),
                    PLACEHOLDER_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PLACEHOLDER_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VALUE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_REQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    OPTIONS = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    OPTIONS_AR = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    REFERENCE_TARGET_ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    VALIDATOR_KIND = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    VALIDATOR_PARAM = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENSITIVITY = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 0
                    ),
                    IS_EXPORTABLE = table.Column<bool>(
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
                    table.PrimaryKey("PK_CUSTOM_FIELDS", x => x.ID);
                    table.CheckConstraint(
                        "CK_CUSTOM_FIELDS_TENANT_SCOPE",
                        "\"TENANT_ID\" IS NULL OR \"IS_GLOBALLY_AVAILABLE\" = 0"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "EXTENSIBLE_ENTITY_TYPES",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OWNING_MODULE = table.Column<string>(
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
                        nullable: false
                    ),
                    PERMISSION_RESOURCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HAS_FRONTEND_SCREEN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_EXTENSIBLE_ENTITY_TYPES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_GROUPS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    STABLE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_GROUPS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_VALUE_SNAPSHOTS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOB_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_FIELD_VALUE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIOR_STATE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    CAPTURED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_VALUE_SNAPSHOTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "CUSTOMFIELDS",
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
                name: "OPTION_SETS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STABLE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_SYSTEM_MANAGED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_OPTION_SETS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "CUSTOMFIELDS",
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
                name: "CUSTOM_FIELD_VALUES",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOM_FIELD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OWNER_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE_TEXT = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    VALUE_NUMBER = table.Column<decimal>(
                        type: "DECIMAL(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    VALUE_BOOLEAN = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    VALUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VALUE_DATE_ONLY = table.Column<DateTime>(type: "DATE", nullable: true),
                    VALUE_TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    VALUE_LONG_TEXT = table.Column<string>(type: "CLOB", nullable: true),
                    VALUE_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    VALUE_TARGET_ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    VALUE_TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_VALUES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOM_FIELD_VALUES_CUSTOM_FIELDS_CUSTOM_FIELD_ID",
                        column: x => x.CUSTOM_FIELD_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "CUSTOM_FIELDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_DEFINITIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    STABLE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                        nullable: true
                    ),
                    IS_REQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SEARCHABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_EXPORTABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SENSITIVITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FIELD_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENT_VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: true
                    ),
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
                    table.PrimaryKey("PK_FIELD_DEFINITIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_DEFINITIONS_FIELD_GROUPS_FIELD_GROUP_ID",
                        column: x => x.FIELD_GROUP_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OPTION_SET_VERSIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPTION_SET_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_OPTION_SET_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPTION_SET_VERSIONS_OPTION_SETS_OPTION_SET_ID",
                        column: x => x.OPTION_SET_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "OPTION_SETS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_VERSIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    OPTION_SET_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VALUE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONFIG_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    PLACEHOLDER_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PLACEHOLDER_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_FIELD_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_VERSIONS_FIELD_DEFINITIONS_FIELD_DEFINITION_ID",
                        column: x => x.FIELD_DEFINITION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_FIELD_VERSIONS_OPTION_SET_VERSIONS_OPTION_SET_VERSION_ID",
                        column: x => x.OPTION_SET_VERSION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "OPTION_SET_VERSIONS",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OPTION_SET_ITEMS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPTION_SET_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                        nullable: true
                    ),
                    COLOR = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_OPTION_SET_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPTION_SET_ITEMS_OPTION_SET_VERSIONS_OPTION_SET_VERSION_ID",
                        column: x => x.OPTION_SET_VERSION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "OPTION_SET_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_VISIBILITY_RULES",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RULE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPRESSION_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_VISIBILITY_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_VISIBILITY_RULES_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FIELD_OPTIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OPTION_SET_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    COLOR = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ICON_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_OPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_OPTIONS_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_FIELD_OPTIONS_OPTION_SET_ITEMS_OPTION_SET_ITEM_ID",
                        column: x => x.OPTION_SET_ITEM_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "OPTION_SET_ITEMS",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ENTITY_FIELD_VALUES",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OWNER_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE_TEXT = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    VALUE_NUMBER = table.Column<decimal>(
                        type: "DECIMAL(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    VALUE_BOOLEAN = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    VALUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VALUE_DATE_ONLY = table.Column<DateTime>(type: "DATE", nullable: true),
                    VALUE_TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    VALUE_LONG_TEXT = table.Column<string>(type: "CLOB", nullable: true),
                    VALUE_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    VALUE_TARGET_ENTITY_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    VALUE_TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VALUE_OPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ENTITY_FIELD_VALUES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_DEFINITIONS_FIELD_DEFINITION_ID",
                        column: x => x.FIELD_DEFINITION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_DEFINITIONS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_OPTIONS_VALUE_OPTION_ID",
                        column: x => x.VALUE_OPTION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_OPTIONS",
                        principalColumn: "ID"
                    );
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ENTITY_FIELD_VALUE_OPTIONS",
                schema: "CUSTOMFIELDS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_FIELD_VALUE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_OPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    OPTION_LABEL_SNAPSHOT = table.Column<string>(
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
                    table.PrimaryKey("PK_ENTITY_FIELD_VALUE_OPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.ENTITY_FIELD_VALUE_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "ENTITY_FIELD_VALUES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.FIELD_OPTION_ID,
                        principalSchema: "CUSTOMFIELDS",
                        principalTable: "FIELD_OPTIONS",
                        principalColumn: "ID"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_ACTOR_ID_TIMESTAMP",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                columns: new[] { "ACTOR_ID", "TIMESTAMP" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_TENANT_ID_FIELD_DEFINITION_ID_TIMESTAMP",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "FIELD_DEFINITION_ID", "TIMESTAMP" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_STARTED_AT",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                column: "STARTED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_TENANT_ID_STATUS",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_CODE",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                column: "TENANT_CODE"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_ID_STATUS",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_CUSTOM_FIELD_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_VALUES",
                column: "CUSTOM_FIELD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_VALUES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_TENANT_ID_ENTITY_TYPE_KEY_OWNER_ENTITY_ID_CUSTOM_FIELD_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_VALUES",
                columns: new[]
                {
                    "TENANT_ID",
                    "ENTITY_TYPE_KEY",
                    "OWNER_ENTITY_ID",
                    "CUSTOM_FIELD_ID",
                },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELD_VALUES",
                columns: new[] { "VALUE_TARGET_ENTITY_TYPE_KEY", "VALUE_TARGET_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELDS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELDS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELDS_TENANT_ID_ENTITY_TYPE_KEY_KEY",
                schema: "CUSTOMFIELDS",
                table: "CUSTOM_FIELDS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                columns: new[] { "ENTITY_FIELD_VALUE_ID", "FIELD_OPTION_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                column: "FIELD_OPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_FIELD_DEFINITION_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                column: "FIELD_DEFINITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_FIELD_VERSION_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                column: "FIELD_VERSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_TENANT_ID_ENTITY_TYPE_KEY_OWNER_ENTITY_ID_FIELD_DEFINITION_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                columns: new[]
                {
                    "TENANT_ID",
                    "ENTITY_TYPE_KEY",
                    "OWNER_ENTITY_ID",
                    "FIELD_DEFINITION_ID",
                },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_VALUE_OPTION_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                column: "VALUE_OPTION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                schema: "CUSTOMFIELDS",
                table: "ENTITY_FIELD_VALUES",
                columns: new[] { "VALUE_TARGET_ENTITY_TYPE_KEY", "VALUE_TARGET_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EXTENSIBLE_ENTITY_TYPES_KEY",
                schema: "CUSTOMFIELDS",
                table: "EXTENSIBLE_ENTITY_TYPES",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_FIELD_GROUP_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_DEFINITIONS",
                column: "FIELD_GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_DEFINITIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_TENANT_ID_ENTITY_TYPE_KEY_STABLE_KEY",
                schema: "CUSTOMFIELDS",
                table: "FIELD_DEFINITIONS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_GROUPS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY_STABLE_KEY",
                schema: "CUSTOMFIELDS",
                table: "FIELD_GROUPS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_FIELD_VERSION_ID_KEY",
                schema: "CUSTOMFIELDS",
                table: "FIELD_OPTIONS",
                columns: new[] { "FIELD_VERSION_ID", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_FIELD_VERSION_ID_OPTION_SET_ITEM_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_OPTIONS",
                columns: new[] { "FIELD_VERSION_ID", "OPTION_SET_ITEM_ID" },
                unique: true,
                filter: "\"OPTION_SET_ITEM_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_OPTION_SET_ITEM_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_OPTIONS",
                column: "OPTION_SET_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_OPTIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_EXPIRES_AT_UTC",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_JOB_RUN_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "JOB_RUN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VALUE_SNAPSHOTS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VALUE_SNAPSHOTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_FIELD_DEFINITION_ID_STATUS",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VERSIONS",
                columns: new[] { "FIELD_DEFINITION_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_FIELD_DEFINITION_ID_VERSION_NUMBER",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VERSIONS",
                columns: new[] { "FIELD_DEFINITION_ID", "VERSION_NUMBER" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_OPTION_SET_VERSION_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VERSIONS",
                column: "OPTION_SET_VERSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VERSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VISIBILITY_RULES_FIELD_VERSION_ID_PRIORITY",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VISIBILITY_RULES",
                columns: new[] { "FIELD_VERSION_ID", "PRIORITY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VISIBILITY_RULES_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "FIELD_VISIBILITY_RULES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMFIELDS_InboxMessages_ProcessedOn",
                schema: "CUSTOMFIELDS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_ITEMS_OPTION_SET_VERSION_ID_KEY",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SET_ITEMS",
                columns: new[] { "OPTION_SET_VERSION_ID", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_ITEMS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SET_ITEMS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_OPTION_SET_ID_STATUS",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SET_VERSIONS",
                columns: new[] { "OPTION_SET_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_OPTION_SET_ID_VERSION_NUMBER",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SET_VERSIONS",
                columns: new[] { "OPTION_SET_ID", "VERSION_NUMBER" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SET_VERSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SETS_TENANT_ID",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SETS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SETS_TENANT_ID_STABLE_KEY",
                schema: "CUSTOMFIELDS",
                table: "OPTION_SETS",
                columns: new[] { "TENANT_ID", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMFIELDS_OutboxMessages_ProcessedOn",
                schema: "CUSTOMFIELDS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                schema: "CUSTOMFIELDS"
            );

            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                schema: "CUSTOMFIELDS"
            );

            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                schema: "CUSTOMFIELDS"
            );

            migrationBuilder.DropTable(name: "CUSTOM_FIELD_VALUES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "ENTITY_FIELD_VALUE_OPTIONS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "EXTENSIBLE_ENTITY_TYPES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_VALUE_SNAPSHOTS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_VISIBILITY_RULES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "CUSTOM_FIELDS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "ENTITY_FIELD_VALUES", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_OPTIONS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_VERSIONS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "OPTION_SET_ITEMS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_DEFINITIONS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "OPTION_SET_VERSIONS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "FIELD_GROUPS", schema: "CUSTOMFIELDS");

            migrationBuilder.DropTable(name: "OPTION_SETS", schema: "CUSTOMFIELDS");
        }
    }
}
