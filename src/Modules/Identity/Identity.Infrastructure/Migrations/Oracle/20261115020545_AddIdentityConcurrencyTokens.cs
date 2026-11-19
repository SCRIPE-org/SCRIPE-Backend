using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddIdentityConcurrencyTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "WORKSPACES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "USERS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "USER_GROUPS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANTS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATED_AT",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "SYSTEM_SETTINGS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "ROLES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "DELETED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DELETED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_ACTIVE",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_DELETED",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "NOTES",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "MENU_ITEMS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "identity",
                table: "ADMIN_SECURITY_PROFILES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "WORKSPACES"
            );

            migrationBuilder.DropColumn(name: "ROW_VERSION", schema: "IDENTITY", table: "USERS");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "USER_GROUPS"
            );

            migrationBuilder.DropColumn(name: "ROW_VERSION", schema: "IDENTITY", table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "CREATED_AT",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES"
            );

            migrationBuilder.DropColumn(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "SYSTEM_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "SIGNUP_SESSIONS"
            );

            migrationBuilder.DropColumn(name: "ROW_VERSION", schema: "IDENTITY", table: "ROLES");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "O_AUTH_APPLICATIONS"
            );

            migrationBuilder.DropColumn(
                name: "CREATED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "CREATED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "DELETED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "DELETED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "IS_ACTIVE",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "IS_DELETED",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_AT",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "MODIFIED_BY",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "NOTES",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "NOTIFICATION_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "MENU_ITEMS"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "LOGIN_THEMES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS"
            );

            migrationBuilder.DropColumn(name: "ROW_VERSION", schema: "IDENTITY", table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "identity",
                table: "ADMIN_SECURITY_PROFILES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "identity",
                table: "ADMIN_PREFERENCES"
            );

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );
        }
    }
}
