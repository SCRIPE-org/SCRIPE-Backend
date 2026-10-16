using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyDailyStats_ApiKeys_api_key_id",
                table: "ApiKeyDailyStats");

            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyScopeChangeLogs_ApiKeys_api_key_id",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyUsageLogs_ApiKeys_api_key_id",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_subscription_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Integrations",
                table: "Integrations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyUsageLogs",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyScopeChangeLogs",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyDailyStats",
                table: "ApiKeyDailyStats");

            migrationBuilder.RenameTable(
                name: "Integrations",
                newName: "integrations");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                newName: "webhook_subscriptions");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                newName: "webhook_delivery_logs");

            migrationBuilder.RenameTable(
                name: "ApiKeyUsageLogs",
                newName: "api_key_usage_logs");

            migrationBuilder.RenameTable(
                name: "ApiKeyScopeChangeLogs",
                newName: "api_key_scope_change_logs");

            migrationBuilder.RenameTable(
                name: "ApiKeys",
                newName: "api_keys");

            migrationBuilder.RenameTable(
                name: "ApiKeyDailyStats",
                newName: "api_key_daily_stats");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_tenant_id",
                table: "webhook_subscriptions",
                newName: "IX_webhook_subscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_is_active_tenant_id",
                table: "webhook_subscriptions",
                newName: "IX_webhook_subscriptions_is_active_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_is_active",
                table: "webhook_subscriptions",
                newName: "IX_webhook_subscriptions_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_subscription_id_created_at",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_subscription_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_subscription_id",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_status_next_retry_at",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_status_next_retry_at");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_event_tenant_id",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_event_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_event_delivery_id",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_event_delivery_id");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_created_at",
                table: "webhook_delivery_logs",
                newName: "IX_webhook_delivery_logs_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyUsageLogs_requested_at",
                table: "api_key_usage_logs",
                newName: "IX_api_key_usage_logs_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyUsageLogs_api_key_id_requested_at",
                table: "api_key_usage_logs",
                newName: "IX_api_key_usage_logs_api_key_id_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyScopeChangeLogs_api_key_id_changed_at",
                table: "api_key_scope_change_logs",
                newName: "IX_api_key_scope_change_logs_api_key_id_changed_at");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_tenant_id_prefix",
                table: "api_keys",
                newName: "IX_api_keys_tenant_id_prefix");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_tenant_id",
                table: "api_keys",
                newName: "IX_api_keys_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_key_hash",
                table: "api_keys",
                newName: "IX_api_keys_key_hash");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyDailyStats_date",
                table: "api_key_daily_stats",
                newName: "IX_api_key_daily_stats_date");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyDailyStats_api_key_id_date",
                table: "api_key_daily_stats",
                newName: "IX_api_key_daily_stats_api_key_id_date");

            migrationBuilder.AddPrimaryKey(
                name: "PK_integrations",
                table: "integrations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_webhook_subscriptions",
                table: "webhook_subscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_webhook_delivery_logs",
                table: "webhook_delivery_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_api_key_usage_logs",
                table: "api_key_usage_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_api_key_scope_change_logs",
                table: "api_key_scope_change_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_api_keys",
                table: "api_keys",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_api_key_daily_stats",
                table: "api_key_daily_stats",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_api_key_daily_stats_api_keys_api_key_id",
                table: "api_key_daily_stats",
                column: "api_key_id",
                principalTable: "api_keys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_api_key_scope_change_logs_api_keys_api_key_id",
                table: "api_key_scope_change_logs",
                column: "api_key_id",
                principalTable: "api_keys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_api_key_usage_logs_api_keys_api_key_id",
                table: "api_key_usage_logs",
                column: "api_key_id",
                principalTable: "api_keys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_webhook_delivery_logs_webhook_subscriptions_subscription_id",
                table: "webhook_delivery_logs",
                column: "subscription_id",
                principalTable: "webhook_subscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_api_key_daily_stats_api_keys_api_key_id",
                table: "api_key_daily_stats");

            migrationBuilder.DropForeignKey(
                name: "FK_api_key_scope_change_logs_api_keys_api_key_id",
                table: "api_key_scope_change_logs");

            migrationBuilder.DropForeignKey(
                name: "FK_api_key_usage_logs_api_keys_api_key_id",
                table: "api_key_usage_logs");

            migrationBuilder.DropForeignKey(
                name: "FK_webhook_delivery_logs_webhook_subscriptions_subscription_id",
                table: "webhook_delivery_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_integrations",
                table: "integrations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_webhook_subscriptions",
                table: "webhook_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_webhook_delivery_logs",
                table: "webhook_delivery_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_api_keys",
                table: "api_keys");

            migrationBuilder.DropPrimaryKey(
                name: "PK_api_key_usage_logs",
                table: "api_key_usage_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_api_key_scope_change_logs",
                table: "api_key_scope_change_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_api_key_daily_stats",
                table: "api_key_daily_stats");

            migrationBuilder.RenameTable(
                name: "integrations",
                newName: "Integrations");

            migrationBuilder.RenameTable(
                name: "webhook_subscriptions",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "webhook_delivery_logs",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "api_keys",
                newName: "ApiKeys");

            migrationBuilder.RenameTable(
                name: "api_key_usage_logs",
                newName: "ApiKeyUsageLogs");

            migrationBuilder.RenameTable(
                name: "api_key_scope_change_logs",
                newName: "ApiKeyScopeChangeLogs");

            migrationBuilder.RenameTable(
                name: "api_key_daily_stats",
                newName: "ApiKeyDailyStats");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_subscriptions_tenant_id",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_subscriptions_is_active_tenant_id",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_is_active_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_subscriptions_is_active",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_subscription_id_created_at",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_subscription_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_subscription_id",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_status_next_retry_at",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_status_next_retry_at");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_event_tenant_id",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_event_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_event_delivery_id",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_event_delivery_id");

            migrationBuilder.RenameIndex(
                name: "IX_webhook_delivery_logs_created_at",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_api_keys_tenant_id_prefix",
                table: "ApiKeys",
                newName: "IX_ApiKeys_tenant_id_prefix");

            migrationBuilder.RenameIndex(
                name: "IX_api_keys_tenant_id",
                table: "ApiKeys",
                newName: "IX_ApiKeys_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_api_keys_key_hash",
                table: "ApiKeys",
                newName: "IX_ApiKeys_key_hash");

            migrationBuilder.RenameIndex(
                name: "IX_api_key_usage_logs_requested_at",
                table: "ApiKeyUsageLogs",
                newName: "IX_ApiKeyUsageLogs_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_api_key_usage_logs_api_key_id_requested_at",
                table: "ApiKeyUsageLogs",
                newName: "IX_ApiKeyUsageLogs_api_key_id_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_api_key_scope_change_logs_api_key_id_changed_at",
                table: "ApiKeyScopeChangeLogs",
                newName: "IX_ApiKeyScopeChangeLogs_api_key_id_changed_at");

            migrationBuilder.RenameIndex(
                name: "IX_api_key_daily_stats_date",
                table: "ApiKeyDailyStats",
                newName: "IX_ApiKeyDailyStats_date");

            migrationBuilder.RenameIndex(
                name: "IX_api_key_daily_stats_api_key_id_date",
                table: "ApiKeyDailyStats",
                newName: "IX_ApiKeyDailyStats_api_key_id_date");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Integrations",
                table: "Integrations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyUsageLogs",
                table: "ApiKeyUsageLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyScopeChangeLogs",
                table: "ApiKeyScopeChangeLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyDailyStats",
                table: "ApiKeyDailyStats",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyDailyStats_ApiKeys_api_key_id",
                table: "ApiKeyDailyStats",
                column: "api_key_id",
                principalTable: "ApiKeys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyScopeChangeLogs_ApiKeys_api_key_id",
                table: "ApiKeyScopeChangeLogs",
                column: "api_key_id",
                principalTable: "ApiKeys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyUsageLogs_ApiKeys_api_key_id",
                table: "ApiKeyUsageLogs",
                column: "api_key_id",
                principalTable: "ApiKeys",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_subscription_id",
                table: "WebhookDeliveryLogs",
                column: "subscription_id",
                principalTable: "WebhookSubscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
