using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial_CRM_Leads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "crm");

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPERATION_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    IDEMPOTENCY_KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    PAYLOAD_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSE_PAYLOAD_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REPLAY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_REPLAYED_AT_UTC = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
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
                    CONTACT_NAME = table.Column<string>(type: "CLOB", nullable: true),
                    COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SUBMISSION_COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SUBMISSION_CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    SUBMISSION_EMAIL = table.Column<string>(
                        type: "VARCHAR2(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SUBMISSION_PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SUBMISSION_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SOURCE_CODE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SOURCE_REFERENCE = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    ESTIMATED_VALUE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    DISQUALIFICATION_REASON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    DISQUALIFICATION_REASON_CODE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    QUALIFICATION_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    QUALIFIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    QUALIFIED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISQUALIFIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTED_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VERIFIED_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_crm_leads", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGACY_TABLE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    LEGACY_ID = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    CRM_ENTITY_TYPE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CRM_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MIGRATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_party_operation_correlations",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CRM_ENTITY_TYPE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CRM_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_KIND = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CORRELATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_crm_party_operation_correlations", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_crm_pipelines", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_record_manager_grants",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MANAGER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TARGET_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TARGET_OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TARGET_ENTITY_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "crm",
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
                schema: "crm",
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
                name: "crm_pipeline_stages",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LABEL_EN = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    LABEL_AR = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    PROBABILITY_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    REQUIRED_EXIT_FIELDS_JSON = table.Column<string>(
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
                    table.PrimaryKey("PK_crm_pipeline_stages", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_stages_crm_pipelines_PIPELINE_ID",
                        column: x => x.PIPELINE_ID,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TENANT_ID",
                schema: "crm",
                table: "crm_idempotency_receipts",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TENANT_ID_OPERATION_KEY_IDEMPOTENCY_KEY_HASH",
                schema: "crm",
                table: "crm_idempotency_receipts",
                columns: new[] { "TENANT_ID", "OPERATION_KEY", "IDEMPOTENCY_KEY_HASH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID",
                schema: "crm",
                table: "crm_leads",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_CREATED_AT",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_EMAIL",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "EMAIL" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_OWNER_TEAM_ID",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_OWNER_USER_ID",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_STATUS",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TENANT_ID",
                schema: "crm",
                table: "crm_legacy_origins",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TENANT_ID_LEGACY_TABLE_LEGACY_ID",
                schema: "crm",
                table: "crm_legacy_origins",
                columns: new[] { "TENANT_ID", "LEGACY_TABLE", "LEGACY_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TENANT_ID",
                schema: "crm",
                table: "crm_party_operation_correlations",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TENANT_ID_CRM_ENTITY_TYPE_CRM_ENTITY_ID",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "TENANT_ID", "CRM_ENTITY_TYPE", "CRM_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TENANT_ID_PARTY_ID",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "TENANT_ID", "PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PIPELINE_ID_SORT_ORDER",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PIPELINE_ID", "SORT_ORDER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PIPELINE_ID_STAGE_KEY",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PIPELINE_ID", "STAGE_KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_TENANT_ID",
                schema: "crm",
                table: "crm_pipeline_stages",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TENANT_ID",
                schema: "crm",
                table: "crm_pipelines",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TENANT_ID_KEY",
                schema: "crm",
                table: "crm_pipelines",
                columns: new[] { "TENANT_ID", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TENANT_ID",
                schema: "crm",
                table: "crm_record_manager_grants",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TENANT_ID_MANAGER_USER_ID_REVOKED_AT_UTC_EXPIRES_AT_UTC",
                schema: "crm",
                table: "crm_record_manager_grants",
                columns: new[]
                {
                    "TENANT_ID",
                    "MANAGER_USER_ID",
                    "REVOKED_AT_UTC",
                    "EXPIRES_AT_UTC",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_idempotency_receipts", schema: "crm");

            migrationBuilder.DropTable(name: "crm_leads", schema: "crm");

            migrationBuilder.DropTable(name: "crm_legacy_origins", schema: "crm");

            migrationBuilder.DropTable(name: "crm_party_operation_correlations", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_stages", schema: "crm");

            migrationBuilder.DropTable(name: "crm_record_manager_grants", schema: "crm");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "crm");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipelines", schema: "crm");
        }
    }
}
