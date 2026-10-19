using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "integrations");

            migrationBuilder.RenameTable(
                name: "webhook_subscriptions",
                newName: "webhook_subscriptions",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "webhook_delivery_logs",
                newName: "webhook_delivery_logs",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "integrations",
                newName: "integrations",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "api_keys",
                newName: "api_keys",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "api_key_usage_logs",
                newName: "api_key_usage_logs",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "api_key_scope_change_logs",
                newName: "api_key_scope_change_logs",
                newSchema: "integrations");

            migrationBuilder.RenameTable(
                name: "api_key_daily_stats",
                newName: "api_key_daily_stats",
                newSchema: "integrations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "webhook_subscriptions",
                schema: "integrations",
                newName: "webhook_subscriptions");

            migrationBuilder.RenameTable(
                name: "webhook_delivery_logs",
                schema: "integrations",
                newName: "webhook_delivery_logs");

            migrationBuilder.RenameTable(
                name: "integrations",
                schema: "integrations",
                newName: "integrations");

            migrationBuilder.RenameTable(
                name: "api_keys",
                schema: "integrations",
                newName: "api_keys");

            migrationBuilder.RenameTable(
                name: "api_key_usage_logs",
                schema: "integrations",
                newName: "api_key_usage_logs");

            migrationBuilder.RenameTable(
                name: "api_key_scope_change_logs",
                schema: "integrations",
                newName: "api_key_scope_change_logs");

            migrationBuilder.RenameTable(
                name: "api_key_daily_stats",
                schema: "integrations",
                newName: "api_key_daily_stats");
        }
    }
}
