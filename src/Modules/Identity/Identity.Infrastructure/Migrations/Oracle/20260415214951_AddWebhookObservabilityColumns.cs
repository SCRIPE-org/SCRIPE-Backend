using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWebhookObservabilityColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EVENTDELIVERYID",
                table: "WebhookDeliveryLogs",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "MAXATTEMPTS",
                table: "WebhookDeliveryLogs",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "NEXTRETRYAT",
                table: "WebhookDeliveryLogs",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "STATUS",
                table: "WebhookDeliveryLogs",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE_TENANTID",
                table: "WebhookSubscriptions",
                columns: new[] { "ISACTIVE", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_CREATEDAT",
                table: "WebhookDeliveryLogs",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EVENTDELIVERYID",
                table: "WebhookDeliveryLogs",
                column: "EVENTDELIVERYID");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT",
                table: "WebhookDeliveryLogs",
                columns: new[] { "STATUS", "NEXTRETRYAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs",
                column: "SUBSCRIPTIONID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE_TENANTID",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_CREATEDAT",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_EVENTDELIVERYID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "EVENTDELIVERYID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "MAXATTEMPTS",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "NEXTRETRYAT",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "STATUS",
                table: "WebhookDeliveryLogs");
        }
    }
}
