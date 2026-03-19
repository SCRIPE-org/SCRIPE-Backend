using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCustomizationSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "allow_admin_theme_override",
                table: "tenant_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "allowed_admin_settings_json",
                table: "tenant_settings",
                type: "character varying(5000)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "allowed_layouts_json",
                table: "tenant_settings",
                type: "character varying(5000)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "custom_features_json",
                table: "tenant_settings",
                type: "character varying(5000)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "dashboard_theme_json",
                table: "tenant_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "draft_branding_json",
                table: "tenant_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_safe_mode",
                table: "tenant_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "login_branding_json",
                table: "tenant_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "login_text_overrides_json",
                table: "tenant_settings",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "privacy_policy_url",
                table: "tenant_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "settings_version",
                table: "tenant_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "slot_config_json",
                table: "tenant_settings",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "terms_of_service_url",
                table: "tenant_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "admin_settings_json",
                table: "admins",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "login_themes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    preview_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    thumbnail_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    theme_data_json = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    theme_schema_version = table.Column<int>(type: "integer", nullable: false),
                    is_free = table.Column<bool>(type: "boolean", nullable: false),
                    required_edition = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    usage_count = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_login_themes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "settings_audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    previous_value_json = table.Column<string>(type: "text", nullable: true),
                    new_value_json = table.Column<string>(type: "text", nullable: true),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_settings_audit_logs_admins_changed_by_admin_id",
                        column: x => x.changed_by_admin_id,
                        principalTable: "admins",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_settings_audit_logs_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "system_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    default_theme_json = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    layout_catalog_json = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    slot_registry_json = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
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
                    table.PrimaryKey("PK_system_settings", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_category",
                table: "login_themes",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active",
                table: "login_themes",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_required_edition",
                table: "login_themes",
                column: "required_edition");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_slug",
                table: "login_themes",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_changed_by_admin_id",
                table: "settings_audit_logs",
                column: "changed_by_admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id",
                table: "settings_audit_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id_changed_at",
                table: "settings_audit_logs",
                columns: new[] { "tenant_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id_version_number",
                table: "settings_audit_logs",
                columns: new[] { "tenant_id", "version_number" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "login_themes");

            migrationBuilder.DropTable(
                name: "settings_audit_logs");

            migrationBuilder.DropTable(
                name: "system_settings");

            migrationBuilder.DropColumn(
                name: "allow_admin_theme_override",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "allowed_admin_settings_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "allowed_layouts_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "custom_features_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "dashboard_theme_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "draft_branding_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "is_safe_mode",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "login_branding_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "login_text_overrides_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "privacy_policy_url",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "settings_version",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "slot_config_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "terms_of_service_url",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "admin_settings_json",
                table: "admins");
        }
    }
}
