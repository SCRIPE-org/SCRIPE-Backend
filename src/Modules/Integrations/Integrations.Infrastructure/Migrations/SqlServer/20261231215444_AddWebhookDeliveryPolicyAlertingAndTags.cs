using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWebhookDeliveryPolicyAlertingAndTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AlertFailureRatePercent",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "AlertWindowMinutes",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<bool>(
                name: "AlertingEnabled",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DeadLetterEnabled",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "InitialRetryDelaySeconds",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "MaxRetryDelaySeconds",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 1800);

            migrationBuilder.AddColumn<int>(
                name: "RetryBackoffStrategy",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "SubscribeAllEvents",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "TimeoutSeconds",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 30);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlertFailureRatePercent",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "AlertWindowMinutes",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "AlertingEnabled",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "DeadLetterEnabled",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "InitialRetryDelaySeconds",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "MaxRetryDelaySeconds",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "RetryBackoffStrategy",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "SubscribeAllEvents",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "Tags",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "TimeoutSeconds",
                schema: "integrations",
                table: "WebhookSubscriptions");
        }
    }
}
