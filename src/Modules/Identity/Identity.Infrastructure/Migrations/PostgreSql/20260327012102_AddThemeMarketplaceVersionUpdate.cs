using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddThemeMarketplaceVersionUpdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "auth_pages_branding_json",
                table: "tenant_settings",
                type: "character varying(15000)",
                maxLength: 15000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "draft_auth_pages_branding_json",
                table: "tenant_settings",
                type: "character varying(15000)",
                maxLength: 15000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "accent_color",
                table: "login_themes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "author_name",
                table: "login_themes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "compatible_layouts",
                table: "login_themes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deprecated_at",
                table: "login_themes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "deprecation_notice",
                table: "login_themes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "featured_until",
                table: "login_themes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "has_accessibility_preset",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "has_content_blocks",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "has_dark_mode",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_featured",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_new",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "like_count",
                table: "login_themes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "long_description",
                table: "login_themes",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "preview_dark_image_url",
                table: "login_themes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "published_at",
                table: "login_themes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "replaced_by_slug",
                table: "login_themes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "screenshots_json",
                table: "login_themes",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tags_json",
                table: "login_themes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "target_industry",
                table: "login_themes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "version",
                table: "login_themes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tenant_theme_favorites",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    favorited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_theme_favorites", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_admins_admin_id",
                        column: x => x.admin_id,
                        principalTable: "admins",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalTable: "login_themes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "theme_apply_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    theme_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    applied_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    previous_theme_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    was_published = table.Column<bool>(type: "boolean", nullable: false),
                    merge_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_theme_apply_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_admins_admin_id",
                        column: x => x.admin_id,
                        principalTable: "admins",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalTable: "login_themes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_like_count",
                table: "login_themes",
                columns: new[] { "is_active", "like_count" });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_usage_count",
                table: "login_themes",
                columns: new[] { "is_active", "usage_count" });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_featured",
                table: "login_themes",
                column: "is_featured");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_new",
                table: "login_themes",
                column: "is_new");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_target_industry",
                table: "login_themes",
                column: "target_industry");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id",
                table: "tenant_theme_favorites",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id_login_theme_id",
                table: "tenant_theme_favorites",
                columns: new[] { "admin_id", "login_theme_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_login_theme_id",
                table: "tenant_theme_favorites",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_tenant_id",
                table: "tenant_theme_favorites",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_admin_id",
                table: "theme_apply_logs",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_login_theme_id",
                table: "theme_apply_logs",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id",
                table: "theme_apply_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id_applied_at",
                table: "theme_apply_logs",
                columns: new[] { "tenant_id", "applied_at" });

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_theme_slug",
                table: "theme_apply_logs",
                column: "theme_slug");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_theme_favorites");

            migrationBuilder.DropTable(
                name: "theme_apply_logs");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_is_active_like_count",
                table: "login_themes");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_is_active_usage_count",
                table: "login_themes");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_is_featured",
                table: "login_themes");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_is_new",
                table: "login_themes");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_target_industry",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "auth_pages_branding_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "draft_auth_pages_branding_json",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "accent_color",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "author_name",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "compatible_layouts",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "deprecated_at",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "deprecation_notice",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "featured_until",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "has_accessibility_preset",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "has_content_blocks",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "has_dark_mode",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "is_featured",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "is_new",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "like_count",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "long_description",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "preview_dark_image_url",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "published_at",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "replaced_by_slug",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "screenshots_json",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "tags_json",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "target_industry",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "version",
                table: "login_themes");
        }
    }
}
