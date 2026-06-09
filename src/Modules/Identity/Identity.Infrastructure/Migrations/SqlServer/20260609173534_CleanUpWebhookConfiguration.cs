using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class CleanUpWebhookConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_IsDeleted",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_IsSuccess",
                table: "WebhookDeliveryLogs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_IsDeleted",
                table: "WebhookSubscriptions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_IsSuccess",
                table: "WebhookDeliveryLogs",
                column: "IsSuccess");
        }
    }
}
