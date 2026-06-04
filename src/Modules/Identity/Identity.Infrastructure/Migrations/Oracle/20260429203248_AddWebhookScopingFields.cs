using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWebhookScopingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PLATFORMEVENTSONLY",
                table: "WebhookSubscriptions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "EVENTTENANTID",
                table: "WebhookDeliveryLogs",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EVENTTENANTID",
                table: "WebhookDeliveryLogs",
                column: "EVENTTENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_EVENTTENANTID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "PLATFORMEVENTSONLY",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "EVENTTENANTID",
                table: "WebhookDeliveryLogs");
        }
    }
}
