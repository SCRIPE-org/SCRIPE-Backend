using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class CleanUpWebhookConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_ISDELETED",
                table: "WebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveryLogs_ISSUCCESS",
                table: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                newName: "WEBHOOKSUBSCRIPTIONS");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                newName: "WEBHOOKDELIVERYLOGS");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_TENANTID",
                table: "WEBHOOKSUBSCRIPTIONS",
                newName: "IX_WEBHOOKSUBSCRIPTIONS_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE_TENANTID",
                table: "WEBHOOKSUBSCRIPTIONS",
                newName: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE",
                table: "WEBHOOKSUBSCRIPTIONS",
                newName: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_STATUS_NEXTRETRYAT");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_EVENTTENANTID",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_EVENTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_EVENTDELIVERYID",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_EVENTDELIVERYID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_CREATEDAT",
                table: "WEBHOOKDELIVERYLOGS",
                newName: "IX_WEBHOOKDELIVERYLOGS_CREATEDAT");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEBHOOKSUBSCRIPTIONS",
                table: "WEBHOOKSUBSCRIPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEBHOOKDELIVERYLOGS",
                table: "WEBHOOKDELIVERYLOGS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_WEBHOOKDELIVERYLOGS_WEBHOOKSUBSCRIPTIONS_SUBSCRIPTIONID",
                table: "WEBHOOKDELIVERYLOGS",
                column: "SUBSCRIPTIONID",
                principalTable: "WEBHOOKSUBSCRIPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WEBHOOKDELIVERYLOGS_WEBHOOKSUBSCRIPTIONS_SUBSCRIPTIONID",
                table: "WEBHOOKDELIVERYLOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEBHOOKSUBSCRIPTIONS",
                table: "WEBHOOKSUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEBHOOKDELIVERYLOGS",
                table: "WEBHOOKDELIVERYLOGS");

            migrationBuilder.RenameTable(
                name: "WEBHOOKSUBSCRIPTIONS",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "WEBHOOKDELIVERYLOGS",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_TENANTID",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE_TENANTID",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_ISACTIVE_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID_CREATEDAT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_STATUS_NEXTRETRYAT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_EVENTTENANTID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_EVENTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_EVENTDELIVERYID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_EVENTDELIVERYID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_CREATEDAT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_CREATEDAT");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISDELETED",
                table: "WebhookSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_ISSUCCESS",
                table: "WebhookDeliveryLogs",
                column: "ISSUCCESS");

            migrationBuilder.AddForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs",
                column: "SUBSCRIPTIONID",
                principalTable: "WebhookSubscriptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
