using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddWebhookScopingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "platform_events_only",
                table: "WebhookSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "event_tenant_id",
                table: "WebhookDeliveryLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_event_tenant_id",
                table: "WebhookDeliveryLogs",
                column: "event_tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_event_tenant_id",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "platform_events_only",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "event_tenant_id",
                table: "WebhookDeliveryLogs");
        }
    }
}
