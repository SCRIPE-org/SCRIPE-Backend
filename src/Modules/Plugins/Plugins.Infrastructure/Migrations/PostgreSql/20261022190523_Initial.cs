using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "plugins");

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "plugins",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_definitions",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    description_ar = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    tier = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    scope = table.Column<int>(type: "integer", nullable: false),
                    developer_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    manifest_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    icon_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    screenshots_json = table.Column<string>(type: "text", nullable: true),
                    color_hue = table.Column<int>(type: "integer", nullable: true),
                    color_chroma = table.Column<double>(type: "double precision", nullable: true),
                    workspace_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    assembly_name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    entry_point_type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    base_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    frontend_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    webhook_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_definitions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_versions",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    release_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    release_notes_ar = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    manifest_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    is_latest = table.Column<bool>(type: "boolean", nullable: false),
                    released_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_versions_plugin_definitions_plugin_definition_id",
                        column: x => x.plugin_definition_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_installations",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    settings_json = table.Column<string>(type: "text", nullable: true),
                    installed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    installed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_health_check_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    health_check_passing = table.Column<bool>(type: "boolean", nullable: false),
                    consecutive_health_check_fails = table.Column<int>(
                        type: "integer",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_installations", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_installations_plugin_definitions_plugin_definition_id",
                        column: x => x.plugin_definition_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_plugin_installations_plugin_versions_plugin_version_id",
                        column: x => x.plugin_version_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_api_keys",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    key_prefix = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_api_keys", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_api_keys_plugin_installations_plugin_installation_id",
                        column: x => x.plugin_installation_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_installations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_data_stores",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    @namespace = table.Column<string>(
                        name: "namespace",
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    value_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    value_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_data_stores", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_data_stores_plugin_installations_plugin_installation~",
                        column: x => x.plugin_installation_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_installations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_execution_logs",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    http_method = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    http_status_code = table.Column<int>(type: "integer", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    executed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_execution_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_execution_logs_plugin_installations_plugin_installat~",
                        column: x => x.plugin_installation_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_installations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_permission_grants",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_permission_grants", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_permission_grants_plugin_installations_plugin_instal~",
                        column: x => x.plugin_installation_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_installations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "plugin_webhook_subscriptions",
                schema: "plugins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plugin_installation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    callback_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plugin_webhook_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_plugin_webhook_subscriptions_plugin_installations_plugin_in~",
                        column: x => x.plugin_installation_id,
                        principalSchema: "plugins",
                        principalTable: "plugin_installations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugins_InboxMessages_ProcessedOn",
                schema: "plugins",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugins_OutboxMessages_ProcessedOn",
                schema: "plugins",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_api_keys_key_hash",
                schema: "plugins",
                table: "plugin_api_keys",
                column: "key_hash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_api_keys_plugin_installation_id_tenant_id",
                schema: "plugins",
                table: "plugin_api_keys",
                columns: new[] { "plugin_installation_id", "tenant_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_data_stores_plugin_installation_id_namespace_key",
                schema: "plugins",
                table: "plugin_data_stores",
                columns: new[] { "plugin_installation_id", "namespace", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_data_stores_tenant_id_plugin_installation_id",
                schema: "plugins",
                table: "plugin_data_stores",
                columns: new[] { "tenant_id", "plugin_installation_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_definitions_developer_tenant_id",
                schema: "plugins",
                table: "plugin_definitions",
                column: "developer_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_definitions_key",
                schema: "plugins",
                table: "plugin_definitions",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_definitions_status",
                schema: "plugins",
                table: "plugin_definitions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_definitions_tier",
                schema: "plugins",
                table: "plugin_definitions",
                column: "tier"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_plugin_installation_id_executed_at",
                schema: "plugins",
                table: "plugin_execution_logs",
                columns: new[] { "plugin_installation_id", "executed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_execution_logs_tenant_id",
                schema: "plugins",
                table: "plugin_execution_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_installations_plugin_definition_id",
                schema: "plugins",
                table: "plugin_installations",
                column: "plugin_definition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_installations_plugin_version_id",
                schema: "plugins",
                table: "plugin_installations",
                column: "plugin_version_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_installations_status",
                schema: "plugins",
                table: "plugin_installations",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_installations_tenant_id",
                schema: "plugins",
                table: "plugin_installations",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_installations_tenant_id_plugin_definition_id",
                schema: "plugins",
                table: "plugin_installations",
                columns: new[] { "tenant_id", "plugin_definition_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_permission_grants_plugin_installation_id_permission",
                schema: "plugins",
                table: "plugin_permission_grants",
                columns: new[] { "plugin_installation_id", "permission" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_permission_grants_tenant_id",
                schema: "plugins",
                table: "plugin_permission_grants",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_versions_plugin_definition_id_is_latest",
                schema: "plugins",
                table: "plugin_versions",
                columns: new[] { "plugin_definition_id", "is_latest" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_versions_plugin_definition_id_version",
                schema: "plugins",
                table: "plugin_versions",
                columns: new[] { "plugin_definition_id", "version" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_webhook_subscriptions_plugin_installation_id_event_t~",
                schema: "plugins",
                table: "plugin_webhook_subscriptions",
                columns: new[] { "plugin_installation_id", "event_type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_plugin_webhook_subscriptions_tenant_id",
                schema: "plugins",
                table: "plugin_webhook_subscriptions",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "inbox_messages", schema: "plugins");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_api_keys", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_data_stores", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_execution_logs", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_permission_grants", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_webhook_subscriptions", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_installations", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_versions", schema: "plugins");

            migrationBuilder.DropTable(name: "plugin_definitions", schema: "plugins");
        }
    }
}
