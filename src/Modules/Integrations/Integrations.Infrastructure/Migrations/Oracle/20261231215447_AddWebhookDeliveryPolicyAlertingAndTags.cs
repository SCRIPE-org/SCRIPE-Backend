using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWebhookDeliveryPolicyAlertingAndTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ALERTING_ENABLED",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ALERT_FAILURE_RATE_PERCENT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "ALERT_WINDOW_MINUTES",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<bool>(
                name: "DEAD_LETTER_ENABLED",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "INITIAL_RETRY_DELAY_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "MAX_RETRY_DELAY_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 1800);

            migrationBuilder.AddColumn<int>(
                name: "RETRY_BACKOFF_STRATEGY",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "SUBSCRIBE_ALL_EVENTS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TAGS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NVARCHAR2(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "TIMEOUT_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 30);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ALERTING_ENABLED",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "ALERT_FAILURE_RATE_PERCENT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "ALERT_WINDOW_MINUTES",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "DEAD_LETTER_ENABLED",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "INITIAL_RETRY_DELAY_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "MAX_RETRY_DELAY_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "RETRY_BACKOFF_STRATEGY",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "SUBSCRIBE_ALL_EVENTS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "TAGS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "TIMEOUT_SECONDS",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");
        }
    }
}
