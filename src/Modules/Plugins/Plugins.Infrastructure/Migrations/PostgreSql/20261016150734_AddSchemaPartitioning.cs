using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_webhook_subscriptions",
                newName: "plugin_webhook_subscriptions",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_versions",
                newName: "plugin_versions",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_permission_grants",
                newName: "plugin_permission_grants",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_installations",
                newName: "plugin_installations",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_execution_logs",
                newName: "plugin_execution_logs",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_definitions",
                newName: "plugin_definitions",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_data_stores",
                newName: "plugin_data_stores",
                newSchema: "plugins");

            migrationBuilder.RenameTable(
                name: "plugin_api_keys",
                newName: "plugin_api_keys",
                newSchema: "plugins");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "plugin_webhook_subscriptions",
                schema: "plugins",
                newName: "plugin_webhook_subscriptions");

            migrationBuilder.RenameTable(
                name: "plugin_versions",
                schema: "plugins",
                newName: "plugin_versions");

            migrationBuilder.RenameTable(
                name: "plugin_permission_grants",
                schema: "plugins",
                newName: "plugin_permission_grants");

            migrationBuilder.RenameTable(
                name: "plugin_installations",
                schema: "plugins",
                newName: "plugin_installations");

            migrationBuilder.RenameTable(
                name: "plugin_execution_logs",
                schema: "plugins",
                newName: "plugin_execution_logs");

            migrationBuilder.RenameTable(
                name: "plugin_definitions",
                schema: "plugins",
                newName: "plugin_definitions");

            migrationBuilder.RenameTable(
                name: "plugin_data_stores",
                schema: "plugins",
                newName: "plugin_data_stores");

            migrationBuilder.RenameTable(
                name: "plugin_api_keys",
                schema: "plugins",
                newName: "plugin_api_keys");
        }
    }
}
