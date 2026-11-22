using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "COMPLIANCE");

            migrationBuilder.CreateTable(
                name: "DATA_INVENTORY_ITEMS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODULE_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ENTITY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    FIELD_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    NOTE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    DATA_CATEGORY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    IS_ANONYMIZED_ON_ERASURE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    IS_INCLUDED_IN_EXPORT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LEGAL_BASIS = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_DATA_INVENTORY_ITEMS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "COMPLIANCE",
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
                name: "OUTBOX_MESSAGES",
                schema: "COMPLIANCE",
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
                name: "REGULATION_PROFILES",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    JURISDICTION = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    DSR_DEADLINE_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULT_RETENTION_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    REFERENCE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CURRENT_CONSENT_VERSION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_REGULATION_PROFILES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "COMPLIANCE_REPORTS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REPORT_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    REGULATION_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERIOD_START = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PERIOD_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FILE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    FILE_SIZE_BYTES = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    IS_READY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    GENERATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_COMPLIANCE_REPORTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPLIANCE_REPORTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                        column: x => x.REGULATION_PROFILE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "REGULATION_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CONSENT_PURPOSES",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REGULATION_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    LEGAL_BASIS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    IS_REQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_CONSENT_PURPOSES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENT_PURPOSES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                        column: x => x.REGULATION_PROFILE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "REGULATION_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DATA_SUBJECT_REQUESTS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SUBJECT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT_EMAIL = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    REQUEST_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REGULATION_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEADLINE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ASSIGNED_TO_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOLUTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    EXPORT_FILE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    EXPORT_GENERATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPORT_DATA_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERASURE_CONFIRMED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERASURE_EXECUTE_AFTER = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    REQUESTER_NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_DATA_SUBJECT_REQUESTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DATA_SUBJECT_REQUESTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                        column: x => x.REGULATION_PROFILE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "REGULATION_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RETENTION_POLICIES",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REGULATION_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RETENTION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MIN_RETENTION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_RETENTION_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRY_ACTION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NEXT_EVALUATION_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_RETENTION_POLICIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RETENTION_POLICIES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                        column: x => x.REGULATION_PROFILE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "REGULATION_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CONSENT_RECORDS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENT_VERSION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    IP_ADDRESS = table.Column<string>(
                        type: "VARCHAR2(45)",
                        maxLength: 45,
                        nullable: true
                    ),
                    USER_AGENT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    REGULATION_BASIS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    COLLECTION_METHOD = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RECORDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_CONSENT_RECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENT_RECORDS_CONSENT_PURPOSES_PURPOSE_ID",
                        column: x => x.PURPOSE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "CONSENT_PURPOSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CONSENT_SNAPSHOTS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURPOSE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENT_ACTION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSENT_VERSION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    LAST_UPDATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REQUIRES_RE_CONSENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_CONSENT_SNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONSENT_SNAPSHOTS_CONSENT_PURPOSES_PURPOSE_ID",
                        column: x => x.PURPOSE_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "CONSENT_PURPOSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DSR_MODULE_EXECUTIONS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATA_SUBJECT_REQUEST_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODULE_NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    IS_COMPLETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PROCESSED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_DSR_MODULE_EXECUTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                        column: x => x.DATA_SUBJECT_REQUEST_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "DATA_SUBJECT_REQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DSR_STATUS_HISTORIES",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATA_SUBJECT_REQUEST_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    OCCURRED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_DSR_STATUS_HISTORIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                        column: x => x.DATA_SUBJECT_REQUEST_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "DATA_SUBJECT_REQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RETENTION_EXECUTIONS",
                schema: "COMPLIANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RETENTION_POLICY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECORDS_PROCESSED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDS_ANONYMIZED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECORDS_DELETED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SUCCESSFUL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_RETENTION_EXECUTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RETENTION_EXECUTIONS_RETENTION_POLICIES_RETENTION_POLICY_ID",
                        column: x => x.RETENTION_POLICY_ID,
                        principalSchema: "COMPLIANCE",
                        principalTable: "RETENTION_POLICIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPLIANCE_REPORTS_REGULATION_PROFILE_ID",
                schema: "COMPLIANCE",
                table: "COMPLIANCE_REPORTS",
                column: "REGULATION_PROFILE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPLIANCE_REPORTS_TENANT_ID",
                schema: "COMPLIANCE",
                table: "COMPLIANCE_REPORTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONSENT_PURPOSES_REGULATION_PROFILE_ID_KEY",
                schema: "COMPLIANCE",
                table: "CONSENT_PURPOSES",
                columns: new[] { "REGULATION_PROFILE_ID", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONSENT_RECORDS_PURPOSE_ID",
                schema: "COMPLIANCE",
                table: "CONSENT_RECORDS",
                column: "PURPOSE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONSENT_RECORDS_TENANT_ID_SUBJECT_ID",
                schema: "COMPLIANCE",
                table: "CONSENT_RECORDS",
                columns: new[] { "TENANT_ID", "SUBJECT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONSENT_SNAPSHOTS_PURPOSE_ID",
                schema: "COMPLIANCE",
                table: "CONSENT_SNAPSHOTS",
                column: "PURPOSE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONSENT_SNAPSHOTS_TENANT_ID_SUBJECT_ID_PURPOSE_ID",
                schema: "COMPLIANCE",
                table: "CONSENT_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "SUBJECT_ID", "PURPOSE_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATA_INVENTORY_ITEMS_TENANT_ID",
                schema: "COMPLIANCE",
                table: "DATA_INVENTORY_ITEMS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATA_INVENTORY_ITEMS_TENANT_ID_MODULE_NAME_ENTITY_NAME_FIELD_NAME",
                schema: "COMPLIANCE",
                table: "DATA_INVENTORY_ITEMS",
                columns: new[] { "TENANT_ID", "MODULE_NAME", "ENTITY_NAME", "FIELD_NAME" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_REGULATION_PROFILE_ID",
                schema: "COMPLIANCE",
                table: "DATA_SUBJECT_REQUESTS",
                column: "REGULATION_PROFILE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_STATUS",
                schema: "COMPLIANCE",
                table: "DATA_SUBJECT_REQUESTS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_TENANT_ID",
                schema: "COMPLIANCE",
                table: "DATA_SUBJECT_REQUESTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUEST_ID_MODULE_NAME",
                schema: "COMPLIANCE",
                table: "DSR_MODULE_EXECUTIONS",
                columns: new[] { "DATA_SUBJECT_REQUEST_ID", "MODULE_NAME" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUEST_ID",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES",
                column: "DATA_SUBJECT_REQUEST_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPLIANCE_InboxMessages_ProcessedOn",
                schema: "COMPLIANCE",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMPLIANCE_OutboxMessages_ProcessedOn",
                schema: "COMPLIANCE",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_REGULATION_PROFILES_CODE",
                schema: "COMPLIANCE",
                table: "REGULATION_PROFILES",
                column: "CODE",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_RETENTION_EXECUTIONS_RETENTION_POLICY_ID",
                schema: "COMPLIANCE",
                table: "RETENTION_EXECUTIONS",
                column: "RETENTION_POLICY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RETENTION_POLICIES_REGULATION_PROFILE_ID",
                schema: "COMPLIANCE",
                table: "RETENTION_POLICIES",
                column: "REGULATION_PROFILE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RETENTION_POLICIES_TENANT_ID",
                schema: "COMPLIANCE",
                table: "RETENTION_POLICIES",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COMPLIANCE_REPORTS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "CONSENT_RECORDS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "CONSENT_SNAPSHOTS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "DATA_INVENTORY_ITEMS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "DSR_MODULE_EXECUTIONS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "DSR_STATUS_HISTORIES", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "RETENTION_EXECUTIONS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "CONSENT_PURPOSES", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "DATA_SUBJECT_REQUESTS", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "RETENTION_POLICIES", schema: "COMPLIANCE");

            migrationBuilder.DropTable(name: "REGULATION_PROFILES", schema: "COMPLIANCE");
        }
    }
}
