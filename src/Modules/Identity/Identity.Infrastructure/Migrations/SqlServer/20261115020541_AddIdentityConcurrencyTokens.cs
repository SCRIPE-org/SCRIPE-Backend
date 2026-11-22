using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddIdentityConcurrencyTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "Workspaces",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "Users",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "UserGroups",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                schema: "identity",
                table: "TenantThemeFavorites",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                schema: "identity",
                table: "TenantThemeFavorites",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                schema: "identity",
                table: "TenantThemeFavorites",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                schema: "identity",
                table: "TenantThemeFavorites",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "TenantSettings",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "Tenants",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "TenantMenuOverrides",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "TenantDomains",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "SystemSettings",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                schema: "identity",
                table: "SignupSessions",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                schema: "identity",
                table: "SignupSessions",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                schema: "identity",
                table: "SignupSessions",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "Roles",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "OAuthApplications",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                schema: "identity",
                table: "NotificationPreferences",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                schema: "identity",
                table: "NotificationPreferences",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                schema: "identity",
                table: "NotificationPreferences",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                schema: "identity",
                table: "NotificationPreferences",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "identity",
                table: "NotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                schema: "identity",
                table: "NotificationPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                schema: "identity",
                table: "NotificationPreferences",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                schema: "identity",
                table: "NotificationPreferences",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                schema: "identity",
                table: "NotificationPreferences",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "NotificationPreferences",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "MenuItems",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "LoginThemes",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "IdentityProviders",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "DashboardPresets",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "AdminSecurityProfiles",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "Admins",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "AdminPreferences",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "identity",
                table: "AdminPasskeys",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "Workspaces"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "identity", table: "Users");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "UserGroups"
            );

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "identity",
                table: "TenantThemeFavorites"
            );

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                schema: "identity",
                table: "TenantThemeFavorites"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                schema: "identity",
                table: "TenantThemeFavorites"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                schema: "identity",
                table: "TenantThemeFavorites"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "identity", table: "Tenants");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "TenantMenuOverrides"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "SystemSettings"
            );

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                schema: "identity",
                table: "SignupSessions"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                schema: "identity",
                table: "SignupSessions"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                schema: "identity",
                table: "SignupSessions"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "identity", table: "Roles");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "OAuthApplications"
            );

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "Notes",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "NotificationPreferences"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "identity", table: "MenuItems");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "LoginThemes"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "IdentityProviders"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "DashboardPresets"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "AdminSecurityProfiles"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "identity", table: "Admins");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "AdminPreferences"
            );

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "identity",
                table: "AdminPasskeys"
            );
        }
    }
}
