using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddIdentityConcurrencyTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "workspaces",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "users",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "user_groups",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "tenants",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                schema: "identity",
                table: "tenant_theme_favorites",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "identity",
                table: "tenant_theme_favorites",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                schema: "identity",
                table: "tenant_theme_favorites",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                schema: "identity",
                table: "tenant_theme_favorites",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "tenant_settings",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "tenant_menu_overrides",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "tenant_domains",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "system_settings",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "identity",
                table: "signup_sessions",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                schema: "identity",
                table: "signup_sessions",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                schema: "identity",
                table: "signup_sessions",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "roles",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "o_auth_applications",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                schema: "identity",
                table: "notification_preferences",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                schema: "identity",
                table: "notification_preferences",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                schema: "identity",
                table: "notification_preferences",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "deleted_by",
                schema: "identity",
                table: "notification_preferences",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "identity",
                table: "notification_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_deleted",
                schema: "identity",
                table: "notification_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                schema: "identity",
                table: "notification_preferences",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                schema: "identity",
                table: "notification_preferences",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "notes",
                schema: "identity",
                table: "notification_preferences",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "notification_preferences",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "menu_items",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "login_themes",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "identity_providers",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "dashboard_presets",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "admins",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "admin_security_profiles",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "admin_preferences",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "identity",
                table: "admin_passkeys",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "workspaces"
            );

            migrationBuilder.DropColumn(name: "row_version", schema: "identity", table: "users");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "user_groups"
            );

            migrationBuilder.DropColumn(name: "row_version", schema: "identity", table: "tenants");

            migrationBuilder.DropColumn(
                name: "created_at",
                schema: "identity",
                table: "tenant_theme_favorites"
            );

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "identity",
                table: "tenant_theme_favorites"
            );

            migrationBuilder.DropColumn(
                name: "modified_at",
                schema: "identity",
                table: "tenant_theme_favorites"
            );

            migrationBuilder.DropColumn(
                name: "modified_by",
                schema: "identity",
                table: "tenant_theme_favorites"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "tenant_menu_overrides"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "system_settings"
            );

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "identity",
                table: "signup_sessions"
            );

            migrationBuilder.DropColumn(
                name: "modified_at",
                schema: "identity",
                table: "signup_sessions"
            );

            migrationBuilder.DropColumn(
                name: "modified_by",
                schema: "identity",
                table: "signup_sessions"
            );

            migrationBuilder.DropColumn(name: "row_version", schema: "identity", table: "roles");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "o_auth_applications"
            );

            migrationBuilder.DropColumn(
                name: "created_at",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "deleted_at",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "deleted_by",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "is_deleted",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "modified_at",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "modified_by",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "notes",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "notification_preferences"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "menu_items"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "login_themes"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "identity_providers"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "dashboard_presets"
            );

            migrationBuilder.DropColumn(name: "row_version", schema: "identity", table: "admins");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "admin_security_profiles"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "admin_preferences"
            );

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "identity",
                table: "admin_passkeys"
            );
        }
    }
}
