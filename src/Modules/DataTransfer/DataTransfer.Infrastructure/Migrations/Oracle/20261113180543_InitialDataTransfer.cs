using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class InitialDataTransfer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "datatransfer");

            migrationBuilder.EnsureSchema(name: "DATATRANSFER");

            migrationBuilder.CreateTable(
                name: "data_transfer_jobs",
                schema: "datatransfer",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENTITY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    IS_MULTI_SHEET = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IMPORT_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ONBOARDING_MODE = table.Column<string>(
                        type: "VARCHAR2(48)",
                        maxLength: 48,
                        nullable: false
                    ),
                    ALLOW_CREATE_MISSING_LOOKUPS = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    FILE_FORMAT = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    ORIGINAL_FILE_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALID_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMMITTED_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATED_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UPDATED_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REJECTED_ROWS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    QUOTA_RESOURCE_TYPE = table.Column<string>(
                        type: "VARCHAR2(80)",
                        maxLength: 80,
                        nullable: true
                    ),
                    QUOTA_LEASE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVED_QUOTA_SLOTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE_BLOB_KEY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    REJECTED_BLOB_KEY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    EXPORT_BLOB_KEY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ACTOR_SNAPSHOT_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 8000,
                        nullable: true
                    ),
                    MAPPING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 16000,
                        nullable: true
                    ),
                    SHEET_MAPPINGS_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 16000,
                        nullable: true
                    ),
                    ERROR_SUMMARY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    STARTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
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
                    table.PrimaryKey("PK_data_transfer_jobs", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "external_legacy_key_maps",
                schema: "datatransfer",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    EXTERNAL_KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    INTERNAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    JOB_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_external_legacy_key_maps", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "DATATRANSFER",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    OPERATION = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "DATATRANSFER",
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
                schema: "DATATRANSFER",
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
                name: "saved_mapping_presets",
                schema: "datatransfer",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    IMPORT_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    MAPPING_JSON = table.Column<string>(
                        type: "CLOB",
                        maxLength: 16000,
                        nullable: false
                    ),
                    IS_DEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(2000)", nullable: true),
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
                    table.PrimaryKey("PK_saved_mapping_presets", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_data_transfer_jobs_EXPIRES_AT_UTC",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_data_transfer_jobs_TENANT_ID_STATUS_CREATED_AT",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                columns: new[] { "TENANT_ID", "STATUS", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_EXTERNAL_KEY",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TENANT_ID", "ENTITY_KEY", "EXTERNAL_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_INTERNAL_ENTITY_ID",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TENANT_ID", "ENTITY_KEY", "INTERNAL_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "DATATRANSFER",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "DATATRANSFER",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATATRANSFER_InboxMessages_ProcessedOn",
                schema: "DATATRANSFER",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DATATRANSFER_OutboxMessages_ProcessedOn",
                schema: "DATATRANSFER",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_saved_mapping_presets_TENANT_ID_ENTITY_KEY_NAME",
                schema: "datatransfer",
                table: "saved_mapping_presets",
                columns: new[] { "TENANT_ID", "ENTITY_KEY", "NAME" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "data_transfer_jobs", schema: "datatransfer");

            migrationBuilder.DropTable(name: "external_legacy_key_maps", schema: "datatransfer");

            migrationBuilder.DropTable(name: "IDEMPOTENCY_RECEIPTS", schema: "DATATRANSFER");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "DATATRANSFER");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "DATATRANSFER");

            migrationBuilder.DropTable(name: "saved_mapping_presets", schema: "datatransfer");
        }
    }
}
