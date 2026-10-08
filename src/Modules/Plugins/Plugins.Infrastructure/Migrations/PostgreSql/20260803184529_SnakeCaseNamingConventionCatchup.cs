using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PluginApiKeys_PluginInstallations_plugin_installation_id",
                table: "PluginApiKeys");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginDataStores_PluginInstallations_plugin_installation_id",
                table: "PluginDataStores");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginExecutionLogs_PluginInstallations_plugin_installation~",
                table: "PluginExecutionLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginInstallations_PluginDefinitions_plugin_definition_id",
                table: "PluginInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginInstallations_PluginVersions_plugin_version_id",
                table: "PluginInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginPermissionGrants_PluginInstallations_plugin_installat~",
                table: "PluginPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginVersions_PluginDefinitions_plugin_definition_id",
                table: "PluginVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginWebhookSubscriptions_PluginInstallations_plugin_insta~",
                table: "PluginWebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginWebhookSubscriptions",
                table: "PluginWebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginVersions",
                table: "PluginVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginPermissionGrants",
                table: "PluginPermissionGrants");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginInstallations",
                table: "PluginInstallations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginExecutionLogs",
                table: "PluginExecutionLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginDefinitions",
                table: "PluginDefinitions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginDataStores",
                table: "PluginDataStores");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PluginApiKeys",
                table: "PluginApiKeys");

            migrationBuilder.RenameTable(
                name: "PluginWebhookSubscriptions",
                newName: "plugin_webhook_subscriptions");

            migrationBuilder.RenameTable(
                name: "PluginVersions",
                newName: "plugin_versions");

            migrationBuilder.RenameTable(
                name: "PluginPermissionGrants",
                newName: "plugin_permission_grants");

            migrationBuilder.RenameTable(
                name: "PluginInstallations",
                newName: "plugin_installations");

            migrationBuilder.RenameTable(
                name: "PluginExecutionLogs",
                newName: "plugin_execution_logs");

            migrationBuilder.RenameTable(
                name: "PluginDefinitions",
                newName: "plugin_definitions");

            migrationBuilder.RenameTable(
                name: "PluginDataStores",
                newName: "plugin_data_stores");

            migrationBuilder.RenameTable(
                name: "PluginApiKeys",
                newName: "plugin_api_keys");

            migrationBuilder.RenameIndex(
                name: "IX_PluginWebhookSubscriptions_tenant_id",
                table: "plugin_webhook_subscriptions",
                newName: "IX_plugin_webhook_subscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginWebhookSubscriptions_plugin_installation_id_event_type",
                table: "plugin_webhook_subscriptions",
                newName: "IX_plugin_webhook_subscriptions_plugin_installation_id_event_t~");

            migrationBuilder.RenameIndex(
                name: "IX_PluginVersions_plugin_definition_id_version",
                table: "plugin_versions",
                newName: "IX_plugin_versions_plugin_definition_id_version");

            migrationBuilder.RenameIndex(
                name: "IX_PluginVersions_plugin_definition_id_is_latest",
                table: "plugin_versions",
                newName: "IX_plugin_versions_plugin_definition_id_is_latest");

            migrationBuilder.RenameIndex(
                name: "IX_PluginPermissionGrants_tenant_id",
                table: "plugin_permission_grants",
                newName: "IX_plugin_permission_grants_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginPermissionGrants_plugin_installation_id_permission",
                table: "plugin_permission_grants",
                newName: "IX_plugin_permission_grants_plugin_installation_id_permission");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_tenant_id_plugin_definition_id",
                table: "plugin_installations",
                newName: "IX_plugin_installations_tenant_id_plugin_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_tenant_id",
                table: "plugin_installations",
                newName: "IX_plugin_installations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_status",
                table: "plugin_installations",
                newName: "IX_plugin_installations_status");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_plugin_version_id",
                table: "plugin_installations",
                newName: "IX_plugin_installations_plugin_version_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_plugin_definition_id",
                table: "plugin_installations",
                newName: "IX_plugin_installations_plugin_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginExecutionLogs_tenant_id",
                table: "plugin_execution_logs",
                newName: "IX_plugin_execution_logs_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginExecutionLogs_plugin_installation_id_executed_at",
                table: "plugin_execution_logs",
                newName: "IX_plugin_execution_logs_plugin_installation_id_executed_at");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_tier",
                table: "plugin_definitions",
                newName: "IX_plugin_definitions_tier");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_status",
                table: "plugin_definitions",
                newName: "IX_plugin_definitions_status");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_key",
                table: "plugin_definitions",
                newName: "IX_plugin_definitions_key");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_developer_tenant_id",
                table: "plugin_definitions",
                newName: "IX_plugin_definitions_developer_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDataStores_tenant_id_plugin_installation_id",
                table: "plugin_data_stores",
                newName: "IX_plugin_data_stores_tenant_id_plugin_installation_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDataStores_plugin_installation_id_namespace_key",
                table: "plugin_data_stores",
                newName: "IX_plugin_data_stores_plugin_installation_id_namespace_key");

            migrationBuilder.RenameIndex(
                name: "IX_PluginApiKeys_plugin_installation_id_tenant_id",
                table: "plugin_api_keys",
                newName: "IX_plugin_api_keys_plugin_installation_id_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PluginApiKeys_key_hash",
                table: "plugin_api_keys",
                newName: "IX_plugin_api_keys_key_hash");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_webhook_subscriptions",
                table: "plugin_webhook_subscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_versions",
                table: "plugin_versions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_permission_grants",
                table: "plugin_permission_grants",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_installations",
                table: "plugin_installations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_execution_logs",
                table: "plugin_execution_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_definitions",
                table: "plugin_definitions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_data_stores",
                table: "plugin_data_stores",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_plugin_api_keys",
                table: "plugin_api_keys",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_api_keys_plugin_installations_plugin_installation_id",
                table: "plugin_api_keys",
                column: "plugin_installation_id",
                principalTable: "plugin_installations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_data_stores_plugin_installations_plugin_installation~",
                table: "plugin_data_stores",
                column: "plugin_installation_id",
                principalTable: "plugin_installations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_execution_logs_plugin_installations_plugin_installat~",
                table: "plugin_execution_logs",
                column: "plugin_installation_id",
                principalTable: "plugin_installations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_installations_plugin_definitions_plugin_definition_id",
                table: "plugin_installations",
                column: "plugin_definition_id",
                principalTable: "plugin_definitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_installations_plugin_versions_plugin_version_id",
                table: "plugin_installations",
                column: "plugin_version_id",
                principalTable: "plugin_versions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_permission_grants_plugin_installations_plugin_instal~",
                table: "plugin_permission_grants",
                column: "plugin_installation_id",
                principalTable: "plugin_installations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_versions_plugin_definitions_plugin_definition_id",
                table: "plugin_versions",
                column: "plugin_definition_id",
                principalTable: "plugin_definitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_plugin_webhook_subscriptions_plugin_installations_plugin_in~",
                table: "plugin_webhook_subscriptions",
                column: "plugin_installation_id",
                principalTable: "plugin_installations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_plugin_api_keys_plugin_installations_plugin_installation_id",
                table: "plugin_api_keys");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_data_stores_plugin_installations_plugin_installation~",
                table: "plugin_data_stores");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_execution_logs_plugin_installations_plugin_installat~",
                table: "plugin_execution_logs");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_installations_plugin_definitions_plugin_definition_id",
                table: "plugin_installations");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_installations_plugin_versions_plugin_version_id",
                table: "plugin_installations");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_permission_grants_plugin_installations_plugin_instal~",
                table: "plugin_permission_grants");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_versions_plugin_definitions_plugin_definition_id",
                table: "plugin_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_plugin_webhook_subscriptions_plugin_installations_plugin_in~",
                table: "plugin_webhook_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_webhook_subscriptions",
                table: "plugin_webhook_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_versions",
                table: "plugin_versions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_permission_grants",
                table: "plugin_permission_grants");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_installations",
                table: "plugin_installations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_execution_logs",
                table: "plugin_execution_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_definitions",
                table: "plugin_definitions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_data_stores",
                table: "plugin_data_stores");

            migrationBuilder.DropPrimaryKey(
                name: "PK_plugin_api_keys",
                table: "plugin_api_keys");

            migrationBuilder.RenameTable(
                name: "plugin_webhook_subscriptions",
                newName: "PluginWebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "plugin_versions",
                newName: "PluginVersions");

            migrationBuilder.RenameTable(
                name: "plugin_permission_grants",
                newName: "PluginPermissionGrants");

            migrationBuilder.RenameTable(
                name: "plugin_installations",
                newName: "PluginInstallations");

            migrationBuilder.RenameTable(
                name: "plugin_execution_logs",
                newName: "PluginExecutionLogs");

            migrationBuilder.RenameTable(
                name: "plugin_definitions",
                newName: "PluginDefinitions");

            migrationBuilder.RenameTable(
                name: "plugin_data_stores",
                newName: "PluginDataStores");

            migrationBuilder.RenameTable(
                name: "plugin_api_keys",
                newName: "PluginApiKeys");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_webhook_subscriptions_tenant_id",
                table: "PluginWebhookSubscriptions",
                newName: "IX_PluginWebhookSubscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_webhook_subscriptions_plugin_installation_id_event_t~",
                table: "PluginWebhookSubscriptions",
                newName: "IX_PluginWebhookSubscriptions_plugin_installation_id_event_type");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_versions_plugin_definition_id_version",
                table: "PluginVersions",
                newName: "IX_PluginVersions_plugin_definition_id_version");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_versions_plugin_definition_id_is_latest",
                table: "PluginVersions",
                newName: "IX_PluginVersions_plugin_definition_id_is_latest");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_permission_grants_tenant_id",
                table: "PluginPermissionGrants",
                newName: "IX_PluginPermissionGrants_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_permission_grants_plugin_installation_id_permission",
                table: "PluginPermissionGrants",
                newName: "IX_PluginPermissionGrants_plugin_installation_id_permission");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_installations_tenant_id_plugin_definition_id",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_tenant_id_plugin_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_installations_tenant_id",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_installations_status",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_status");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_installations_plugin_version_id",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_plugin_version_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_installations_plugin_definition_id",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_plugin_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_execution_logs_tenant_id",
                table: "PluginExecutionLogs",
                newName: "IX_PluginExecutionLogs_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_execution_logs_plugin_installation_id_executed_at",
                table: "PluginExecutionLogs",
                newName: "IX_PluginExecutionLogs_plugin_installation_id_executed_at");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_definitions_tier",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_tier");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_definitions_status",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_status");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_definitions_key",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_key");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_definitions_developer_tenant_id",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_developer_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_data_stores_tenant_id_plugin_installation_id",
                table: "PluginDataStores",
                newName: "IX_PluginDataStores_tenant_id_plugin_installation_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_data_stores_plugin_installation_id_namespace_key",
                table: "PluginDataStores",
                newName: "IX_PluginDataStores_plugin_installation_id_namespace_key");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_api_keys_plugin_installation_id_tenant_id",
                table: "PluginApiKeys",
                newName: "IX_PluginApiKeys_plugin_installation_id_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_plugin_api_keys_key_hash",
                table: "PluginApiKeys",
                newName: "IX_PluginApiKeys_key_hash");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginWebhookSubscriptions",
                table: "PluginWebhookSubscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginVersions",
                table: "PluginVersions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginPermissionGrants",
                table: "PluginPermissionGrants",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginInstallations",
                table: "PluginInstallations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginExecutionLogs",
                table: "PluginExecutionLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginDefinitions",
                table: "PluginDefinitions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginDataStores",
                table: "PluginDataStores",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginApiKeys",
                table: "PluginApiKeys",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_PluginApiKeys_PluginInstallations_plugin_installation_id",
                table: "PluginApiKeys",
                column: "plugin_installation_id",
                principalTable: "PluginInstallations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginDataStores_PluginInstallations_plugin_installation_id",
                table: "PluginDataStores",
                column: "plugin_installation_id",
                principalTable: "PluginInstallations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginExecutionLogs_PluginInstallations_plugin_installation~",
                table: "PluginExecutionLogs",
                column: "plugin_installation_id",
                principalTable: "PluginInstallations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginInstallations_PluginDefinitions_plugin_definition_id",
                table: "PluginInstallations",
                column: "plugin_definition_id",
                principalTable: "PluginDefinitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginInstallations_PluginVersions_plugin_version_id",
                table: "PluginInstallations",
                column: "plugin_version_id",
                principalTable: "PluginVersions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginPermissionGrants_PluginInstallations_plugin_installat~",
                table: "PluginPermissionGrants",
                column: "plugin_installation_id",
                principalTable: "PluginInstallations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginVersions_PluginDefinitions_plugin_definition_id",
                table: "PluginVersions",
                column: "plugin_definition_id",
                principalTable: "PluginDefinitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginWebhookSubscriptions_PluginInstallations_plugin_insta~",
                table: "PluginWebhookSubscriptions",
                column: "plugin_installation_id",
                principalTable: "PluginInstallations",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
