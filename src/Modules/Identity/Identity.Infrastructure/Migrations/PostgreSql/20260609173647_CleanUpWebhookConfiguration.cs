using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CleanUpWebhookConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_subscription_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_is_deleted",
                table: "WebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_is_success",
                table: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                newName: "webhook_subscriptions");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                newName: "webhook_delivery_logs");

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

            migrationBuilder.AddPrimaryKey(
                name: "PK_webhook_subscriptions",
                table: "webhook_subscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_webhook_delivery_logs",
                table: "webhook_delivery_logs",
                column: "id");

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
                name: "FK_webhook_delivery_logs_webhook_subscriptions_subscription_id",
                table: "webhook_delivery_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_webhook_subscriptions",
                table: "webhook_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_webhook_delivery_logs",
                table: "webhook_delivery_logs");

            migrationBuilder.RenameTable(
                name: "webhook_subscriptions",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "webhook_delivery_logs",
                newName: "WebhookDeliveryLogs");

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

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_is_deleted",
                table: "WebhookSubscriptions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_is_success",
                table: "WebhookDeliveryLogs",
                column: "is_success");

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
