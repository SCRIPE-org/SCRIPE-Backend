using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddWebhookObservabilityColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "event_delivery_id",
                table: "WebhookDeliveryLogs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "max_attempts",
                table: "WebhookDeliveryLogs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "next_retry_at",
                table: "WebhookDeliveryLogs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "status",
                table: "WebhookDeliveryLogs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_is_active_tenant_id",
                table: "WebhookSubscriptions",
                columns: new[] { "is_active", "tenant_id" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_created_at",
                table: "WebhookDeliveryLogs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_event_delivery_id",
                table: "WebhookDeliveryLogs",
                column: "event_delivery_id");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_status_next_retry_at",
                table: "WebhookDeliveryLogs",
                columns: new[] { "status", "next_retry_at" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_subscription_id",
                table: "WebhookDeliveryLogs",
                column: "subscription_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_is_active_tenant_id",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_created_at",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_event_delivery_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_status_next_retry_at",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_subscription_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "event_delivery_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "max_attempts",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "next_retry_at",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "status",
                table: "WebhookDeliveryLogs");
        }
    }
}
