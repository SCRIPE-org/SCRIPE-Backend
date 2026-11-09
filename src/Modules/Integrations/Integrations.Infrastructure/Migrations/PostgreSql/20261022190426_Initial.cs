using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "integrations");

            migrationBuilder.CreateTable(
                name: "api_keys",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    prefix = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    key_hash = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    scopes = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rate_limit_per_minute = table.Column<int>(type: "integer", nullable: true),
                    burst_allowance_percent = table.Column<int>(type: "integer", nullable: true),
                    monthly_quota = table.Column<int>(type: "integer", nullable: true),
                    quota_reset_day = table.Column<int>(type: "integer", nullable: false),
                    alert_threshold_percent = table.Column<int>(type: "integer", nullable: false),
                    total_hits = table.Column<long>(type: "bigint", nullable: false),
                    total_success_hits = table.Column<long>(type: "bigint", nullable: false),
                    total_failure_hits = table.Column<long>(type: "bigint", nullable: false),
                    last_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_used_from_ip = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ip_whitelist = table.Column<string>(type: "text", nullable: true),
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
                    table.PrimaryKey("PK_api_keys", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "integrations",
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
                name: "integrations",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_integrations", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "integrations",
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
                name: "webhook_subscriptions",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scope = table.Column<int>(type: "integer", nullable: false),
                    url = table.Column<string>(
                        type: "character varying(2048)",
                        maxLength: 2048,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    events = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    secret = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    previous_secret = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    previous_secret_expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    max_retries = table.Column<int>(type: "integer", nullable: false),
                    consecutive_failures = table.Column<int>(type: "integer", nullable: false),
                    max_consecutive_failures = table.Column<int>(type: "integer", nullable: false),
                    last_delivery_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_delivery_status = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    total_deliveries = table.Column<long>(type: "bigint", nullable: false),
                    successful_deliveries = table.Column<long>(type: "bigint", nullable: false),
                    failed_deliveries = table.Column<long>(type: "bigint", nullable: false),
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
                    table.PrimaryKey("PK_webhook_subscriptions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "api_key_daily_stats",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    total_hits = table.Column<long>(type: "bigint", nullable: false),
                    success_hits = table.Column<long>(type: "bigint", nullable: false),
                    failure_hits = table.Column<long>(type: "bigint", nullable: false),
                    avg_response_time_ms = table.Column<double>(
                        type: "double precision",
                        precision: 10,
                        scale: 2,
                        nullable: false
                    ),
                    peak_hits_in_hour = table.Column<long>(type: "bigint", nullable: false),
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
                    table.PrimaryKey("PK_api_key_daily_stats", x => x.id);
                    table.ForeignKey(
                        name: "FK_api_key_daily_stats_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "integrations",
                        principalTable: "api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "api_key_scope_change_logs",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_scopes = table.Column<string>(type: "text", nullable: false),
                    new_scopes = table.Column<string>(type: "text", nullable: false),
                    changed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    changed_by_user_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    changed_by_user_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_api_key_scope_change_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_api_key_scope_change_logs_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "integrations",
                        principalTable: "api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "api_key_usage_logs",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    method = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    response_time_ms = table.Column<int>(type: "integer", nullable: false),
                    ip_address = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    requested_at = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_api_key_usage_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_api_key_usage_logs_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "integrations",
                        principalTable: "api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "webhook_delivery_logs",
                schema: "integrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_type = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    payload_json = table.Column<string>(type: "text", nullable: false),
                    request_url = table.Column<string>(
                        type: "character varying(2048)",
                        maxLength: 2048,
                        nullable: false
                    ),
                    request_headers = table.Column<string>(type: "text", nullable: true),
                    http_status_code = table.Column<int>(type: "integer", nullable: false),
                    response_body = table.Column<string>(
                        type: "character varying(2048)",
                        maxLength: 2048,
                        nullable: true
                    ),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    next_retry_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    attempt_number = table.Column<int>(type: "integer", nullable: false),
                    latency_ms = table.Column<double>(type: "double precision", nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_webhook_delivery_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_webhook_delivery_logs_webhook_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalSchema: "integrations",
                        principalTable: "webhook_subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_key_daily_stats_api_key_id_date",
                schema: "integrations",
                table: "api_key_daily_stats",
                columns: new[] { "api_key_id", "date" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_key_daily_stats_date",
                schema: "integrations",
                table: "api_key_daily_stats",
                column: "date"
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_key_scope_change_logs_api_key_id_changed_at",
                schema: "integrations",
                table: "api_key_scope_change_logs",
                columns: new[] { "api_key_id", "changed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_key_usage_logs_api_key_id_requested_at",
                schema: "integrations",
                table: "api_key_usage_logs",
                columns: new[] { "api_key_id", "requested_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_key_usage_logs_requested_at",
                schema: "integrations",
                table: "api_key_usage_logs",
                column: "requested_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_key_hash",
                schema: "integrations",
                table: "api_keys",
                column: "key_hash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_tenant_id",
                schema: "integrations",
                table: "api_keys",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_tenant_id_prefix",
                schema: "integrations",
                table: "api_keys",
                columns: new[] { "tenant_id", "prefix" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_integrations_InboxMessages_ProcessedOn",
                schema: "integrations",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_integrations_OutboxMessages_ProcessedOn",
                schema: "integrations",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_created_at",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "created_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_event_delivery_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "event_delivery_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_event_tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "event_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_status_next_retry_at",
                schema: "integrations",
                table: "webhook_delivery_logs",
                columns: new[] { "status", "next_retry_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_subscription_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "subscription_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_delivery_logs_subscription_id_created_at",
                schema: "integrations",
                table: "webhook_delivery_logs",
                columns: new[] { "subscription_id", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscriptions_is_active",
                schema: "integrations",
                table: "webhook_subscriptions",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscriptions_is_active_tenant_id",
                schema: "integrations",
                table: "webhook_subscriptions",
                columns: new[] { "is_active", "tenant_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscriptions_tenant_id",
                schema: "integrations",
                table: "webhook_subscriptions",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "api_key_daily_stats", schema: "integrations");

            migrationBuilder.DropTable(name: "api_key_scope_change_logs", schema: "integrations");

            migrationBuilder.DropTable(name: "api_key_usage_logs", schema: "integrations");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "integrations");

            migrationBuilder.DropTable(name: "integrations", schema: "integrations");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "integrations");

            migrationBuilder.DropTable(name: "webhook_delivery_logs", schema: "integrations");

            migrationBuilder.DropTable(name: "api_keys", schema: "integrations");

            migrationBuilder.DropTable(name: "webhook_subscriptions", schema: "integrations");
        }
    }
}
