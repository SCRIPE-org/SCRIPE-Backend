using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "INTEGRATIONS");

            migrationBuilder.CreateTable(
                name: "API_KEYS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PREFIX = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SCOPES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RATE_LIMIT_PER_MINUTE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    BURST_ALLOWANCE_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MONTHLY_QUOTA = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    QUOTA_RESET_DAY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ALERT_THRESHOLD_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    TOTAL_SUCCESS_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    TOTAL_FAILURE_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_USED_FROM_IP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IP_WHITELIST = table.Column<string>(type: "CLOB", nullable: true),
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
                    table.PrimaryKey("PK_API_KEYS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "INTEGRATIONS",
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
                schema: "INTEGRATIONS",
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
                name: "INTEGRATIONS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_INTEGRATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "INTEGRATIONS",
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
                name: "WEBHOOK_SUBSCRIPTIONS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EVENTS = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: false),
                    SECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    PREVIOUS_SECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    PREVIOUS_SECRET_EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAX_RETRIES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSECUTIVE_FAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_CONSECUTIVE_FAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_DELIVERY_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_DELIVERY_STATUS = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    TOTAL_DELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    SUCCESSFUL_DELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    FAILED_DELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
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
                    table.PrimaryKey("PK_WEBHOOK_SUBSCRIPTIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "API_KEY_DAILY_STATS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    API_KEY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    TOTAL_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    SUCCESS_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    FAILURE_HITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    AVG_RESPONSE_TIME_MS = table.Column<double>(type: "BINARY_DOUBLE", precision: 10, scale: 2, nullable: false),
                    PEAK_HITS_IN_HOUR = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_API_KEY_DAILY_STATS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_API_KEY_DAILY_STATS_API_KEYS_API_KEY_ID",
                        column: x => x.API_KEY_ID,
                        principalSchema: "INTEGRATIONS",
                        principalTable: "API_KEYS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "API_KEY_SCOPE_CHANGE_LOGS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    API_KEY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUS_SCOPES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    NEW_SCOPES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    CHANGED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CHANGED_BY_USER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CHANGED_BY_USER_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_API_KEY_SCOPE_CHANGE_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_API_KEY_SCOPE_CHANGE_LOGS_API_KEYS_API_KEY_ID",
                        column: x => x.API_KEY_ID,
                        principalSchema: "INTEGRATIONS",
                        principalTable: "API_KEYS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "API_KEY_USAGE_LOGS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    API_KEY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    METHOD = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSE_TIME_MS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IP_ADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    REQUESTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_API_KEY_USAGE_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_API_KEY_USAGE_LOGS_API_KEYS_API_KEY_ID",
                        column: x => x.API_KEY_ID,
                        principalSchema: "INTEGRATIONS",
                        principalTable: "API_KEYS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WEBHOOK_DELIVERY_LOGS",
                schema: "INTEGRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENT_DELIVERY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENT_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENT_TYPE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PAYLOAD_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    REQUEST_URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    REQUEST_HEADERS = table.Column<string>(type: "CLOB", nullable: true),
                    HTTP_STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSE_BODY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: true),
                    ERROR_MESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEXT_RETRY_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAX_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ATTEMPT_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LATENCY_MS = table.Column<double>(type: "BINARY_DOUBLE", nullable: false),
                    IS_SUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WEBHOOK_DELIVERY_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WEBHOOK_DELIVERY_LOGS_WEBHOOK_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                        column: x => x.SUBSCRIPTION_ID,
                        principalSchema: "INTEGRATIONS",
                        principalTable: "WEBHOOK_SUBSCRIPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_API_KEY_DAILY_STATS_API_KEY_ID_DATE",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                columns: new[] { "API_KEY_ID", "DATE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_API_KEY_DAILY_STATS_DATE",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                column: "DATE");

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_API_KEY_SCOPE_CHANGE_LOGS_API_KEY_ID_CHANGED_AT",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                columns: new[] { "API_KEY_ID", "CHANGED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_API_KEY_USAGE_LOGS_API_KEY_ID_REQUESTED_AT",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                columns: new[] { "API_KEY_ID", "REQUESTED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_API_KEY_USAGE_LOGS_REQUESTED_AT",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                column: "REQUESTED_AT");

            migrationBuilder.CreateIndex(
                name: "IX_API_KEYS_KEY_HASH",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                column: "KEY_HASH",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_API_KEYS_TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_API_KEYS_TENANT_ID_PREFIX",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                columns: new[] { "TENANT_ID", "PREFIX" });

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "INTEGRATIONS",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "INTEGRATIONS",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_INTEGRATIONS_InboxMessages_ProcessedOn",
                schema: "INTEGRATIONS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_INTEGRATIONS_OutboxMessages_ProcessedOn",
                schema: "INTEGRATIONS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_CREATED_AT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "CREATED_AT");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_DELIVERY_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "EVENT_DELIVERY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "EVENT_TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_STATUS_NEXT_RETRY_AT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                columns: new[] { "STATUS", "NEXT_RETRY_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "SUBSCRIPTION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID_CREATED_AT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                columns: new[] { "SUBSCRIPTION_ID", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                column: "IS_ACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE_TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                columns: new[] { "IS_ACTIVE", "TENANT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "API_KEY_DAILY_STATS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "API_KEY_SCOPE_CHANGE_LOGS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "API_KEY_USAGE_LOGS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "INTEGRATIONS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "WEBHOOK_DELIVERY_LOGS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "API_KEYS",
                schema: "INTEGRATIONS");

            migrationBuilder.DropTable(
                name: "WEBHOOK_SUBSCRIPTIONS",
                schema: "INTEGRATIONS");
        }
    }
}
