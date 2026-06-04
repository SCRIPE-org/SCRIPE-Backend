using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWebhookObservabilityColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EventDeliveryId",
                table: "WebhookDeliveryLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "MaxAttempts",
                table: "WebhookDeliveryLogs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextRetryAt",
                table: "WebhookDeliveryLogs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "WebhookDeliveryLogs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_IsActive_TenantId",
                table: "WebhookSubscriptions",
                columns: new[] { "IsActive", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_CreatedAt",
                table: "WebhookDeliveryLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EventDeliveryId",
                table: "WebhookDeliveryLogs",
                column: "EventDeliveryId");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_Status_NextRetryAt",
                table: "WebhookDeliveryLogs",
                columns: new[] { "Status", "NextRetryAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_SubscriptionId",
                table: "WebhookDeliveryLogs",
                column: "SubscriptionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_IsActive_TenantId",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_CreatedAt",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_EventDeliveryId",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_Status_NextRetryAt",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_SubscriptionId",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "EventDeliveryId",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "MaxAttempts",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "NextRetryAt",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "WebhookDeliveryLogs");
        }
    }
}
