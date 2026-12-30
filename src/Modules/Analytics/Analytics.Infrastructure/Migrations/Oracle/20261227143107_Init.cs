using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ANALYTICS");

            migrationBuilder.CreateTable(
                name: "ANALYTICS_DAILY_METRICS",
                schema: "ANALYTICS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENT_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    BUCKET_DATE_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COUNT = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    VALUE_SUM = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VALUE_MIN = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    VALUE_MAX = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    LAST_EVENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_ANALYTICS_DAILY_METRICS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ANALYTICS_EVENTS",
                schema: "ANALYTICS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENT_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE_MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SUBJECT_ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SUBJECT_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CORRELATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VALUE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    UNIT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    PAYLOAD_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    OCCURRED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_ANALYTICS_EVENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ANALYTICS",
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
                schema: "ANALYTICS",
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
                name: "OUTBOX_MESSAGES",
                schema: "ANALYTICS",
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

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID",
                schema: "ANALYTICS",
                table: "ANALYTICS_DAILY_METRICS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID_EVENT_NAME_BUCKET_DATE_UTC",
                schema: "ANALYTICS",
                table: "ANALYTICS_DAILY_METRICS",
                columns: new[] { "TENANT_ID", "EVENT_NAME", "BUCKET_DATE_UTC" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_SUBJECT_ENTITY_TYPE_KEY_SUBJECT_ENTITY_ID",
                schema: "ANALYTICS",
                table: "ANALYTICS_EVENTS",
                columns: new[] { "SUBJECT_ENTITY_TYPE_KEY", "SUBJECT_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID",
                schema: "ANALYTICS",
                table: "ANALYTICS_EVENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_EVENT_NAME_OCCURRED_AT",
                schema: "ANALYTICS",
                table: "ANALYTICS_EVENTS",
                columns: new[] { "TENANT_ID", "EVENT_NAME", "OCCURRED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "ANALYTICS",
                table: "ANALYTICS_EVENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"IDEMPOTENCY_KEY\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "ANALYTICS",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "ANALYTICS",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_InboxMessages_ProcessedOn",
                schema: "ANALYTICS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_OutboxMessages_ProcessedOn",
                schema: "ANALYTICS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ANALYTICS_DAILY_METRICS",
                schema: "ANALYTICS");

            migrationBuilder.DropTable(
                name: "ANALYTICS_EVENTS",
                schema: "ANALYTICS");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ANALYTICS");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "ANALYTICS");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "ANALYTICS");
        }
    }
}
