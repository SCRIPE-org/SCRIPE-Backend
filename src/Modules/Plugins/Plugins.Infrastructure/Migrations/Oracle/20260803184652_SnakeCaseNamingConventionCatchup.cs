using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.Oracle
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
                name: "FK_PluginApiKeys_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginApiKeys");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginDataStores_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginDataStores");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginExecutionLogs_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginExecutionLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginInstallations_PluginDefinitions_PLUGINDEFINITIONID",
                table: "PluginInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginInstallations_PluginVersions_PLUGINVERSIONID",
                table: "PluginInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginPermissionGrants_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginPermissionGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginVersions_PluginDefinitions_PLUGINDEFINITIONID",
                table: "PluginVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginWebhookSubscriptions_PluginInstallations_PLUGININSTALLATIONID",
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
                newName: "PLUGIN_WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.RenameTable(
                name: "PluginVersions",
                newName: "PLUGIN_VERSIONS");

            migrationBuilder.RenameTable(
                name: "PluginPermissionGrants",
                newName: "PLUGIN_PERMISSION_GRANTS");

            migrationBuilder.RenameTable(
                name: "PluginInstallations",
                newName: "PLUGIN_INSTALLATIONS");

            migrationBuilder.RenameTable(
                name: "PluginExecutionLogs",
                newName: "PLUGIN_EXECUTION_LOGS");

            migrationBuilder.RenameTable(
                name: "PluginDefinitions",
                newName: "PLUGIN_DEFINITIONS");

            migrationBuilder.RenameTable(
                name: "PluginDataStores",
                newName: "PLUGIN_DATA_STORES");

            migrationBuilder.RenameTable(
                name: "PluginApiKeys",
                newName: "PLUGIN_API_KEYS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGININSTALLATIONID",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENTTYPE",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CALLBACKURL",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "CALLBACK_URL");

            migrationBuilder.RenameIndex(
                name: "IX_PluginWebhookSubscriptions_TENANTID",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginWebhookSubscriptions_PLUGININSTALLATIONID_EVENTTYPE",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATION_ID_EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "RELEASENOTESAR",
                table: "PLUGIN_VERSIONS",
                newName: "RELEASE_NOTES_AR");

            migrationBuilder.RenameColumn(
                name: "RELEASENOTES",
                table: "PLUGIN_VERSIONS",
                newName: "RELEASE_NOTES");

            migrationBuilder.RenameColumn(
                name: "RELEASEDAT",
                table: "PLUGIN_VERSIONS",
                newName: "RELEASED_AT");

            migrationBuilder.RenameColumn(
                name: "PLUGINDEFINITIONID",
                table: "PLUGIN_VERSIONS",
                newName: "PLUGIN_DEFINITION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_VERSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_VERSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MANIFESTJSON",
                table: "PLUGIN_VERSIONS",
                newName: "MANIFEST_JSON");

            migrationBuilder.RenameColumn(
                name: "ISLATEST",
                table: "PLUGIN_VERSIONS",
                newName: "IS_LATEST");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_VERSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_VERSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_VERSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_VERSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_VERSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_VERSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PluginVersions_PLUGINDEFINITIONID_VERSION",
                table: "PLUGIN_VERSIONS",
                newName: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_VERSION");

            migrationBuilder.RenameIndex(
                name: "IX_PluginVersions_PLUGINDEFINITIONID_ISLATEST",
                table: "PLUGIN_VERSIONS",
                newName: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_IS_LATEST");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGININSTALLATIONID",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTEDBYUSERID",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "GRANTED_BY_USER_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PluginPermissionGrants_TENANTID",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "IX_PLUGIN_PERMISSION_GRANTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginPermissionGrants_PLUGININSTALLATIONID_PERMISSION",
                table: "PLUGIN_PERMISSION_GRANTS",
                newName: "IX_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATION_ID_PERMISSION");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SETTINGSJSON",
                table: "PLUGIN_INSTALLATIONS",
                newName: "SETTINGS_JSON");

            migrationBuilder.RenameColumn(
                name: "PLUGINVERSIONID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "PLUGIN_VERSION_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGINDEFINITIONID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "PLUGIN_DEFINITION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_INSTALLATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_INSTALLATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTHEALTHCHECKAT",
                table: "PLUGIN_INSTALLATIONS",
                newName: "LAST_HEALTH_CHECK_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INSTALLEDBYUSERID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "INSTALLED_BY_USER_ID");

            migrationBuilder.RenameColumn(
                name: "INSTALLEDAT",
                table: "PLUGIN_INSTALLATIONS",
                newName: "INSTALLED_AT");

            migrationBuilder.RenameColumn(
                name: "HEALTHCHECKPASSING",
                table: "PLUGIN_INSTALLATIONS",
                newName: "HEALTH_CHECK_PASSING");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_INSTALLATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_INSTALLATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_INSTALLATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_INSTALLATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONSECUTIVEHEALTHCHECKFAILS",
                table: "PLUGIN_INSTALLATIONS",
                newName: "CONSECUTIVE_HEALTH_CHECK_FAILS");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_TENANTID_PLUGINDEFINITIONID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IX_PLUGIN_INSTALLATIONS_TENANT_ID_PLUGIN_DEFINITION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_TENANTID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IX_PLUGIN_INSTALLATIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_STATUS",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IX_PLUGIN_INSTALLATIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_PLUGINVERSIONID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IX_PLUGIN_INSTALLATIONS_PLUGIN_VERSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginInstallations_PLUGINDEFINITIONID",
                table: "PLUGIN_INSTALLATIONS",
                newName: "IX_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGININSTALLATIONID",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSUCCESS",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "IS_SUCCESS");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HTTPSTATUSCODE",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "HTTP_STATUS_CODE");

            migrationBuilder.RenameColumn(
                name: "HTTPMETHOD",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "HTTP_METHOD");

            migrationBuilder.RenameColumn(
                name: "EXECUTEDAT",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "EXECUTED_AT");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DURATIONMS",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "DURATION_MS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PluginExecutionLogs_TENANTID",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "IX_PLUGIN_EXECUTION_LOGS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginExecutionLogs_PLUGININSTALLATIONID_EXECUTEDAT",
                table: "PLUGIN_EXECUTION_LOGS",
                newName: "IX_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATION_ID_EXECUTED_AT");

            migrationBuilder.RenameColumn(
                name: "WORKSPACEKEY",
                table: "PLUGIN_DEFINITIONS",
                newName: "WORKSPACE_KEY");

            migrationBuilder.RenameColumn(
                name: "WEBHOOKURL",
                table: "PLUGIN_DEFINITIONS",
                newName: "WEBHOOK_URL");

            migrationBuilder.RenameColumn(
                name: "SCREENSHOTSJSON",
                table: "PLUGIN_DEFINITIONS",
                newName: "SCREENSHOTS_JSON");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "PLUGIN_DEFINITIONS",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_DEFINITIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_DEFINITIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MANIFESTJSON",
                table: "PLUGIN_DEFINITIONS",
                newName: "MANIFEST_JSON");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_DEFINITIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_DEFINITIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONURL",
                table: "PLUGIN_DEFINITIONS",
                newName: "ICON_URL");

            migrationBuilder.RenameColumn(
                name: "FRONTENDURL",
                table: "PLUGIN_DEFINITIONS",
                newName: "FRONTEND_URL");

            migrationBuilder.RenameColumn(
                name: "ENTRYPOINTTYPE",
                table: "PLUGIN_DEFINITIONS",
                newName: "ENTRY_POINT_TYPE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPERTENANTID",
                table: "PLUGIN_DEFINITIONS",
                newName: "DEVELOPER_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "PLUGIN_DEFINITIONS",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_DEFINITIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_DEFINITIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_DEFINITIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_DEFINITIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COLORHUE",
                table: "PLUGIN_DEFINITIONS",
                newName: "COLOR_HUE");

            migrationBuilder.RenameColumn(
                name: "COLORCHROMA",
                table: "PLUGIN_DEFINITIONS",
                newName: "COLOR_CHROMA");

            migrationBuilder.RenameColumn(
                name: "BASEURL",
                table: "PLUGIN_DEFINITIONS",
                newName: "BASE_URL");

            migrationBuilder.RenameColumn(
                name: "ASSEMBLYNAME",
                table: "PLUGIN_DEFINITIONS",
                newName: "ASSEMBLY_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_TIER",
                table: "PLUGIN_DEFINITIONS",
                newName: "IX_PLUGIN_DEFINITIONS_TIER");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_STATUS",
                table: "PLUGIN_DEFINITIONS",
                newName: "IX_PLUGIN_DEFINITIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_KEY",
                table: "PLUGIN_DEFINITIONS",
                newName: "IX_PLUGIN_DEFINITIONS_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDefinitions_DEVELOPERTENANTID",
                table: "PLUGIN_DEFINITIONS",
                newName: "IX_PLUGIN_DEFINITIONS_DEVELOPER_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "VALUESIZEBYTES",
                table: "PLUGIN_DATA_STORES",
                newName: "VALUE_SIZE_BYTES");

            migrationBuilder.RenameColumn(
                name: "VALUEJSON",
                table: "PLUGIN_DATA_STORES",
                newName: "VALUE_JSON");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_DATA_STORES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGININSTALLATIONID",
                table: "PLUGIN_DATA_STORES",
                newName: "PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_DATA_STORES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_DATA_STORES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_DATA_STORES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_DATA_STORES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_DATA_STORES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_DATA_STORES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_DATA_STORES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_DATA_STORES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDataStores_TENANTID_PLUGININSTALLATIONID",
                table: "PLUGIN_DATA_STORES",
                newName: "IX_PLUGIN_DATA_STORES_TENANT_ID_PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginDataStores_PLUGININSTALLATIONID_NAMESPACE_KEY",
                table: "PLUGIN_DATA_STORES",
                newName: "IX_PLUGIN_DATA_STORES_PLUGIN_INSTALLATION_ID_NAMESPACE_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLUGIN_API_KEYS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PLUGININSTALLATIONID",
                table: "PLUGIN_API_KEYS",
                newName: "PLUGIN_INSTALLATION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLUGIN_API_KEYS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLUGIN_API_KEYS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDAT",
                table: "PLUGIN_API_KEYS",
                newName: "LAST_USED_AT");

            migrationBuilder.RenameColumn(
                name: "KEYPREFIX",
                table: "PLUGIN_API_KEYS",
                newName: "KEY_PREFIX");

            migrationBuilder.RenameColumn(
                name: "KEYHASH",
                table: "PLUGIN_API_KEYS",
                newName: "KEY_HASH");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLUGIN_API_KEYS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLUGIN_API_KEYS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "PLUGIN_API_KEYS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLUGIN_API_KEYS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLUGIN_API_KEYS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLUGIN_API_KEYS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLUGIN_API_KEYS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PluginApiKeys_PLUGININSTALLATIONID_TENANTID",
                table: "PLUGIN_API_KEYS",
                newName: "IX_PLUGIN_API_KEYS_PLUGIN_INSTALLATION_ID_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PluginApiKeys_KEYHASH",
                table: "PLUGIN_API_KEYS",
                newName: "IX_PLUGIN_API_KEYS_KEY_HASH");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_VERSIONS",
                table: "PLUGIN_VERSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_PERMISSION_GRANTS",
                table: "PLUGIN_PERMISSION_GRANTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_INSTALLATIONS",
                table: "PLUGIN_INSTALLATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_EXECUTION_LOGS",
                table: "PLUGIN_EXECUTION_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_DEFINITIONS",
                table: "PLUGIN_DEFINITIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_DATA_STORES",
                table: "PLUGIN_DATA_STORES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLUGIN_API_KEYS",
                table: "PLUGIN_API_KEYS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_API_KEYS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_API_KEYS",
                column: "PLUGIN_INSTALLATION_ID",
                principalTable: "PLUGIN_INSTALLATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_DATA_STORES_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_DATA_STORES",
                column: "PLUGIN_INSTALLATION_ID",
                principalTable: "PLUGIN_INSTALLATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_EXECUTION_LOGS",
                column: "PLUGIN_INSTALLATION_ID",
                principalTable: "PLUGIN_INSTALLATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                table: "PLUGIN_INSTALLATIONS",
                column: "PLUGIN_DEFINITION_ID",
                principalTable: "PLUGIN_DEFINITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_VERSIONS_PLUGIN_VERSION_ID",
                table: "PLUGIN_INSTALLATIONS",
                column: "PLUGIN_VERSION_ID",
                principalTable: "PLUGIN_VERSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_PERMISSION_GRANTS",
                column: "PLUGIN_INSTALLATION_ID",
                principalTable: "PLUGIN_INSTALLATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_VERSIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                table: "PLUGIN_VERSIONS",
                column: "PLUGIN_DEFINITION_ID",
                principalTable: "PLUGIN_DEFINITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                column: "PLUGIN_INSTALLATION_ID",
                principalTable: "PLUGIN_INSTALLATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_API_KEYS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_API_KEYS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_DATA_STORES_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_DATA_STORES");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_EXECUTION_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                table: "PLUGIN_INSTALLATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_VERSIONS_PLUGIN_VERSION_ID",
                table: "PLUGIN_INSTALLATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_PERMISSION_GRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_VERSIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                table: "PLUGIN_VERSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_VERSIONS",
                table: "PLUGIN_VERSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_PERMISSION_GRANTS",
                table: "PLUGIN_PERMISSION_GRANTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_INSTALLATIONS",
                table: "PLUGIN_INSTALLATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_EXECUTION_LOGS",
                table: "PLUGIN_EXECUTION_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_DEFINITIONS",
                table: "PLUGIN_DEFINITIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_DATA_STORES",
                table: "PLUGIN_DATA_STORES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLUGIN_API_KEYS",
                table: "PLUGIN_API_KEYS");

            migrationBuilder.RenameTable(
                name: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                newName: "PluginWebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "PLUGIN_VERSIONS",
                newName: "PluginVersions");

            migrationBuilder.RenameTable(
                name: "PLUGIN_PERMISSION_GRANTS",
                newName: "PluginPermissionGrants");

            migrationBuilder.RenameTable(
                name: "PLUGIN_INSTALLATIONS",
                newName: "PluginInstallations");

            migrationBuilder.RenameTable(
                name: "PLUGIN_EXECUTION_LOGS",
                newName: "PluginExecutionLogs");

            migrationBuilder.RenameTable(
                name: "PLUGIN_DEFINITIONS",
                newName: "PluginDefinitions");

            migrationBuilder.RenameTable(
                name: "PLUGIN_DATA_STORES",
                newName: "PluginDataStores");

            migrationBuilder.RenameTable(
                name: "PLUGIN_API_KEYS",
                newName: "PluginApiKeys");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginWebhookSubscriptions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_INSTALLATION_ID",
                table: "PluginWebhookSubscriptions",
                newName: "PLUGININSTALLATIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginWebhookSubscriptions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginWebhookSubscriptions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginWebhookSubscriptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginWebhookSubscriptions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENT_TYPE",
                table: "PluginWebhookSubscriptions",
                newName: "EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginWebhookSubscriptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginWebhookSubscriptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginWebhookSubscriptions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginWebhookSubscriptions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CALLBACK_URL",
                table: "PluginWebhookSubscriptions",
                newName: "CALLBACKURL");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_TENANT_ID",
                table: "PluginWebhookSubscriptions",
                newName: "IX_PluginWebhookSubscriptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATION_ID_EVENT_TYPE",
                table: "PluginWebhookSubscriptions",
                newName: "IX_PluginWebhookSubscriptions_PLUGININSTALLATIONID_EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "RELEASE_NOTES_AR",
                table: "PluginVersions",
                newName: "RELEASENOTESAR");

            migrationBuilder.RenameColumn(
                name: "RELEASE_NOTES",
                table: "PluginVersions",
                newName: "RELEASENOTES");

            migrationBuilder.RenameColumn(
                name: "RELEASED_AT",
                table: "PluginVersions",
                newName: "RELEASEDAT");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_DEFINITION_ID",
                table: "PluginVersions",
                newName: "PLUGINDEFINITIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginVersions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginVersions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MANIFEST_JSON",
                table: "PluginVersions",
                newName: "MANIFESTJSON");

            migrationBuilder.RenameColumn(
                name: "IS_LATEST",
                table: "PluginVersions",
                newName: "ISLATEST");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginVersions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginVersions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginVersions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginVersions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginVersions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginVersions",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_VERSION",
                table: "PluginVersions",
                newName: "IX_PluginVersions_PLUGINDEFINITIONID_VERSION");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_IS_LATEST",
                table: "PluginVersions",
                newName: "IX_PluginVersions_PLUGINDEFINITIONID_ISLATEST");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginPermissionGrants",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_INSTALLATION_ID",
                table: "PluginPermissionGrants",
                newName: "PLUGININSTALLATIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginPermissionGrants",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginPermissionGrants",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginPermissionGrants",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginPermissionGrants",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTED_BY_USER_ID",
                table: "PluginPermissionGrants",
                newName: "GRANTEDBYUSERID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginPermissionGrants",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginPermissionGrants",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginPermissionGrants",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginPermissionGrants",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_PERMISSION_GRANTS_TENANT_ID",
                table: "PluginPermissionGrants",
                newName: "IX_PluginPermissionGrants_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATION_ID_PERMISSION",
                table: "PluginPermissionGrants",
                newName: "IX_PluginPermissionGrants_PLUGININSTALLATIONID_PERMISSION");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginInstallations",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SETTINGS_JSON",
                table: "PluginInstallations",
                newName: "SETTINGSJSON");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_VERSION_ID",
                table: "PluginInstallations",
                newName: "PLUGINVERSIONID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_DEFINITION_ID",
                table: "PluginInstallations",
                newName: "PLUGINDEFINITIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginInstallations",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginInstallations",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_HEALTH_CHECK_AT",
                table: "PluginInstallations",
                newName: "LASTHEALTHCHECKAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginInstallations",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginInstallations",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INSTALLED_BY_USER_ID",
                table: "PluginInstallations",
                newName: "INSTALLEDBYUSERID");

            migrationBuilder.RenameColumn(
                name: "INSTALLED_AT",
                table: "PluginInstallations",
                newName: "INSTALLEDAT");

            migrationBuilder.RenameColumn(
                name: "HEALTH_CHECK_PASSING",
                table: "PluginInstallations",
                newName: "HEALTHCHECKPASSING");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginInstallations",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginInstallations",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginInstallations",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginInstallations",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONSECUTIVE_HEALTH_CHECK_FAILS",
                table: "PluginInstallations",
                newName: "CONSECUTIVEHEALTHCHECKFAILS");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_INSTALLATIONS_TENANT_ID_PLUGIN_DEFINITION_ID",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_TENANTID_PLUGINDEFINITIONID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_INSTALLATIONS_TENANT_ID",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_INSTALLATIONS_STATUS",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_INSTALLATIONS_PLUGIN_VERSION_ID",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_PLUGINVERSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITION_ID",
                table: "PluginInstallations",
                newName: "IX_PluginInstallations_PLUGINDEFINITIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginExecutionLogs",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_INSTALLATION_ID",
                table: "PluginExecutionLogs",
                newName: "PLUGININSTALLATIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginExecutionLogs",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginExecutionLogs",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESS",
                table: "PluginExecutionLogs",
                newName: "ISSUCCESS");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginExecutionLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginExecutionLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HTTP_STATUS_CODE",
                table: "PluginExecutionLogs",
                newName: "HTTPSTATUSCODE");

            migrationBuilder.RenameColumn(
                name: "HTTP_METHOD",
                table: "PluginExecutionLogs",
                newName: "HTTPMETHOD");

            migrationBuilder.RenameColumn(
                name: "EXECUTED_AT",
                table: "PluginExecutionLogs",
                newName: "EXECUTEDAT");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "PluginExecutionLogs",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DURATION_MS",
                table: "PluginExecutionLogs",
                newName: "DURATIONMS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginExecutionLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginExecutionLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginExecutionLogs",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginExecutionLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_EXECUTION_LOGS_TENANT_ID",
                table: "PluginExecutionLogs",
                newName: "IX_PluginExecutionLogs_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATION_ID_EXECUTED_AT",
                table: "PluginExecutionLogs",
                newName: "IX_PluginExecutionLogs_PLUGININSTALLATIONID_EXECUTEDAT");

            migrationBuilder.RenameColumn(
                name: "WORKSPACE_KEY",
                table: "PluginDefinitions",
                newName: "WORKSPACEKEY");

            migrationBuilder.RenameColumn(
                name: "WEBHOOK_URL",
                table: "PluginDefinitions",
                newName: "WEBHOOKURL");

            migrationBuilder.RenameColumn(
                name: "SCREENSHOTS_JSON",
                table: "PluginDefinitions",
                newName: "SCREENSHOTSJSON");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "PluginDefinitions",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginDefinitions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginDefinitions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MANIFEST_JSON",
                table: "PluginDefinitions",
                newName: "MANIFESTJSON");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginDefinitions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginDefinitions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_URL",
                table: "PluginDefinitions",
                newName: "ICONURL");

            migrationBuilder.RenameColumn(
                name: "FRONTEND_URL",
                table: "PluginDefinitions",
                newName: "FRONTENDURL");

            migrationBuilder.RenameColumn(
                name: "ENTRY_POINT_TYPE",
                table: "PluginDefinitions",
                newName: "ENTRYPOINTTYPE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPER_TENANT_ID",
                table: "PluginDefinitions",
                newName: "DEVELOPERTENANTID");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "PluginDefinitions",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginDefinitions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginDefinitions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginDefinitions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginDefinitions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COLOR_HUE",
                table: "PluginDefinitions",
                newName: "COLORHUE");

            migrationBuilder.RenameColumn(
                name: "COLOR_CHROMA",
                table: "PluginDefinitions",
                newName: "COLORCHROMA");

            migrationBuilder.RenameColumn(
                name: "BASE_URL",
                table: "PluginDefinitions",
                newName: "BASEURL");

            migrationBuilder.RenameColumn(
                name: "ASSEMBLY_NAME",
                table: "PluginDefinitions",
                newName: "ASSEMBLYNAME");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DEFINITIONS_TIER",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_TIER");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DEFINITIONS_STATUS",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DEFINITIONS_KEY",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DEFINITIONS_DEVELOPER_TENANT_ID",
                table: "PluginDefinitions",
                newName: "IX_PluginDefinitions_DEVELOPERTENANTID");

            migrationBuilder.RenameColumn(
                name: "VALUE_SIZE_BYTES",
                table: "PluginDataStores",
                newName: "VALUESIZEBYTES");

            migrationBuilder.RenameColumn(
                name: "VALUE_JSON",
                table: "PluginDataStores",
                newName: "VALUEJSON");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginDataStores",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_INSTALLATION_ID",
                table: "PluginDataStores",
                newName: "PLUGININSTALLATIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginDataStores",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginDataStores",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginDataStores",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginDataStores",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginDataStores",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginDataStores",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginDataStores",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginDataStores",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DATA_STORES_TENANT_ID_PLUGIN_INSTALLATION_ID",
                table: "PluginDataStores",
                newName: "IX_PluginDataStores_TENANTID_PLUGININSTALLATIONID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_DATA_STORES_PLUGIN_INSTALLATION_ID_NAMESPACE_KEY",
                table: "PluginDataStores",
                newName: "IX_PluginDataStores_PLUGININSTALLATIONID_NAMESPACE_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PluginApiKeys",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_INSTALLATION_ID",
                table: "PluginApiKeys",
                newName: "PLUGININSTALLATIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PluginApiKeys",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PluginApiKeys",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_AT",
                table: "PluginApiKeys",
                newName: "LASTUSEDAT");

            migrationBuilder.RenameColumn(
                name: "KEY_PREFIX",
                table: "PluginApiKeys",
                newName: "KEYPREFIX");

            migrationBuilder.RenameColumn(
                name: "KEY_HASH",
                table: "PluginApiKeys",
                newName: "KEYHASH");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PluginApiKeys",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PluginApiKeys",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "PluginApiKeys",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PluginApiKeys",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PluginApiKeys",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PluginApiKeys",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PluginApiKeys",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_API_KEYS_PLUGIN_INSTALLATION_ID_TENANT_ID",
                table: "PluginApiKeys",
                newName: "IX_PluginApiKeys_PLUGININSTALLATIONID_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLUGIN_API_KEYS_KEY_HASH",
                table: "PluginApiKeys",
                newName: "IX_PluginApiKeys_KEYHASH");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginWebhookSubscriptions",
                table: "PluginWebhookSubscriptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginVersions",
                table: "PluginVersions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginPermissionGrants",
                table: "PluginPermissionGrants",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginInstallations",
                table: "PluginInstallations",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginExecutionLogs",
                table: "PluginExecutionLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginDefinitions",
                table: "PluginDefinitions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginDataStores",
                table: "PluginDataStores",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PluginApiKeys",
                table: "PluginApiKeys",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_PluginApiKeys_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginApiKeys",
                column: "PLUGININSTALLATIONID",
                principalTable: "PluginInstallations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginDataStores_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginDataStores",
                column: "PLUGININSTALLATIONID",
                principalTable: "PluginInstallations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginExecutionLogs_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginExecutionLogs",
                column: "PLUGININSTALLATIONID",
                principalTable: "PluginInstallations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginInstallations_PluginDefinitions_PLUGINDEFINITIONID",
                table: "PluginInstallations",
                column: "PLUGINDEFINITIONID",
                principalTable: "PluginDefinitions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginInstallations_PluginVersions_PLUGINVERSIONID",
                table: "PluginInstallations",
                column: "PLUGINVERSIONID",
                principalTable: "PluginVersions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginPermissionGrants_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginPermissionGrants",
                column: "PLUGININSTALLATIONID",
                principalTable: "PluginInstallations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginVersions_PluginDefinitions_PLUGINDEFINITIONID",
                table: "PluginVersions",
                column: "PLUGINDEFINITIONID",
                principalTable: "PluginDefinitions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginWebhookSubscriptions_PluginInstallations_PLUGININSTALLATIONID",
                table: "PluginWebhookSubscriptions",
                column: "PLUGININSTALLATIONID",
                principalTable: "PluginInstallations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
