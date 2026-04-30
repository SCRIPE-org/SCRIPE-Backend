using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWebhookScopingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PlatformEventsOnly",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "EventTenantId",
                table: "WebhookDeliveryLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EventTenantId",
                table: "WebhookDeliveryLogs",
                column: "EventTenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_EventTenantId",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "PlatformEventsOnly",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "EventTenantId",
                table: "WebhookDeliveryLogs");
        }
    }
}
