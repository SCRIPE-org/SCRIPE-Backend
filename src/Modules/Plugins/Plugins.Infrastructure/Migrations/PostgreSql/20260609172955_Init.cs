using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PluginDefinitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    description_ar = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    scope = table.Column<int>(type: "integer", nullable: false),
                    developer_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    manifest_json = table.Column<string>(type: "text", nullable: false),
                    icon_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    screenshots_json = table.Column<string>(type: "text", nullable: true),
                    color_hue = table.Column<int>(type: "integer", nullable: true),
                    color_chroma = table.Column<double>(type: "double precision", nullable: true),
                    workspace_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    assembly_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    entry_point_type = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    frontend_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    webhook_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginDefinitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "PluginVersions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    release_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    release_notes_ar = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    manifest_json = table.Column<string>(type: "text", nullable: false),
                    is_latest = table.Column<bool>(type: "boolean", nullable: false),
                    released_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginVersions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginVersions_PluginDefinitions_plugin_definition_id",
                        column: x => x.plugin_definition_id,
                        principalTable: "PluginDefinitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginInstallations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    settings_json = table.Column<string>(type: "text", nullable: true),
                    installed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    installed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_health_check_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    health_check_passing = table.Column<bool>(type: "boolean", nullable: false),
                    consecutive_health_check_fails = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginInstallations", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginDefinitions_plugin_definition_id",
                        column: x => x.plugin_definition_id,
                        principalTable: "PluginDefinitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginVersions_plugin_version_id",
                        column: x => x.plugin_version_id,
                        principalTable: "PluginVersions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PluginApiKeys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    key_prefix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_used_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginApiKeys", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginApiKeys_PluginInstallations_plugin_installation_id",
                        column: x => x.plugin_installation_id,
                        principalTable: "PluginInstallations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginDataStores",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    @namespace = table.Column<string>(name: "namespace", type: "character varying(100)", maxLength: 100, nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    value_json = table.Column<string>(type: "text", nullable: false),
                    value_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginDataStores", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginDataStores_PluginInstallations_plugin_installation_id",
                        column: x => x.plugin_installation_id,
                        principalTable: "PluginInstallations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginExecutionLogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    http_method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    http_status_code = table.Column<int>(type: "integer", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    executed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginExecutionLogs", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginExecutionLogs_PluginInstallations_plugin_installation~",
                        column: x => x.plugin_installation_id,
                        principalTable: "PluginInstallations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginPermissionGrants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginPermissionGrants", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginPermissionGrants_PluginInstallations_plugin_installat~",
                        column: x => x.plugin_installation_id,
                        principalTable: "PluginInstallations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginWebhookSubscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    callback_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginWebhookSubscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PluginWebhookSubscriptions_PluginInstallations_plugin_insta~",
                        column: x => x.plugin_installation_id,
                        principalTable: "PluginInstallations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_key_hash",
                table: "PluginApiKeys",
                column: "key_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_plugin_installation_id_tenant_id",
                table: "PluginApiKeys",
                columns: new[] { "plugin_installation_id", "tenant_id" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_plugin_installation_id_namespace_key",
                table: "PluginDataStores",
                columns: new[] { "plugin_installation_id", "namespace", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_tenant_id_plugin_installation_id",
                table: "PluginDataStores",
                columns: new[] { "tenant_id", "plugin_installation_id" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_developer_tenant_id",
                table: "PluginDefinitions",
                column: "developer_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_key",
                table: "PluginDefinitions",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_status",
                table: "PluginDefinitions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_tier",
                table: "PluginDefinitions",
                column: "tier");

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_plugin_installation_id_executed_at",
                table: "PluginExecutionLogs",
                columns: new[] { "plugin_installation_id", "executed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_tenant_id",
                table: "PluginExecutionLogs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_plugin_definition_id",
                table: "PluginInstallations",
                column: "plugin_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_plugin_version_id",
                table: "PluginInstallations",
                column: "plugin_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_status",
                table: "PluginInstallations",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_tenant_id",
                table: "PluginInstallations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_tenant_id_plugin_definition_id",
                table: "PluginInstallations",
                columns: new[] { "tenant_id", "plugin_definition_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_plugin_installation_id_permission",
                table: "PluginPermissionGrants",
                columns: new[] { "plugin_installation_id", "permission" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_tenant_id",
                table: "PluginPermissionGrants",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_plugin_definition_id_is_latest",
                table: "PluginVersions",
                columns: new[] { "plugin_definition_id", "is_latest" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_plugin_definition_id_version",
                table: "PluginVersions",
                columns: new[] { "plugin_definition_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_plugin_installation_id_event_type",
                table: "PluginWebhookSubscriptions",
                columns: new[] { "plugin_installation_id", "event_type" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_tenant_id",
                table: "PluginWebhookSubscriptions",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluginApiKeys");

            migrationBuilder.DropTable(
                name: "PluginDataStores");

            migrationBuilder.DropTable(
                name: "PluginExecutionLogs");

            migrationBuilder.DropTable(
                name: "PluginPermissionGrants");

            migrationBuilder.DropTable(
                name: "PluginWebhookSubscriptions");

            migrationBuilder.DropTable(
                name: "PluginInstallations");

            migrationBuilder.DropTable(
                name: "PluginVersions");

            migrationBuilder.DropTable(
                name: "PluginDefinitions");
        }
    }
}
