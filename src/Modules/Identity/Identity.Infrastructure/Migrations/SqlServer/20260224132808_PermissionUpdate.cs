using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PermissionUpdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "CQRS");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                newName: "WebhookSubscriptions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                newName: "WebhookDeliveryLogs",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "Users",
                newName: "Users",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "UserNotifications",
                newName: "UserNotifications",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "UserGroups",
                newName: "UserGroups",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "UserGroupRoles",
                newName: "UserGroupRoles",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "UserGroupRestrictions",
                newName: "UserGroupRestrictions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TenantSettings",
                newName: "TenantSettings",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "Tenants",
                newName: "Tenants",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TenantPermissions",
                newName: "TenantPermissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TenantMenuOverrides",
                newName: "TenantMenuOverrides",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "SentEmailLogs",
                newName: "SentEmailLogs",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "Roles",
                newName: "Roles",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "RolePermissions",
                newName: "RolePermissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "RoleMenuItems",
                newName: "RoleMenuItems",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "RefreshTokens",
                newName: "RefreshTokens",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "Permissions",
                newName: "Permissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "OtpCodes",
                newName: "OtpCodes",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "NotificationPreferences",
                newName: "NotificationPreferences",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "MessageTemplates",
                newName: "MessageTemplates",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "MenuItems",
                newName: "MenuItems",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                newName: "AuditLogs",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "AdminUserGroups",
                newName: "AdminUserGroups",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "Admins",
                newName: "Admins",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "AdminRoles",
                newName: "AdminRoles",
                newSchema: "CQRS");

            migrationBuilder.AddColumn<string>(
                name: "RequiredModule",
                schema: "CQRS",
                table: "Permissions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_RequiredModule",
                schema: "CQRS",
                table: "Permissions",
                column: "RequiredModule");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Permissions_RequiredModule",
                schema: "CQRS",
                table: "Permissions");

            migrationBuilder.DropColumn(
                name: "RequiredModule",
                schema: "CQRS",
                table: "Permissions");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                schema: "CQRS",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                schema: "CQRS",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "Users",
                schema: "CQRS",
                newName: "Users");

            migrationBuilder.RenameTable(
                name: "UserNotifications",
                schema: "CQRS",
                newName: "UserNotifications");

            migrationBuilder.RenameTable(
                name: "UserGroups",
                schema: "CQRS",
                newName: "UserGroups");

            migrationBuilder.RenameTable(
                name: "UserGroupRoles",
                schema: "CQRS",
                newName: "UserGroupRoles");

            migrationBuilder.RenameTable(
                name: "UserGroupRestrictions",
                schema: "CQRS",
                newName: "UserGroupRestrictions");

            migrationBuilder.RenameTable(
                name: "TenantSettings",
                schema: "CQRS",
                newName: "TenantSettings");

            migrationBuilder.RenameTable(
                name: "Tenants",
                schema: "CQRS",
                newName: "Tenants");

            migrationBuilder.RenameTable(
                name: "TenantPermissions",
                schema: "CQRS",
                newName: "TenantPermissions");

            migrationBuilder.RenameTable(
                name: "TenantMenuOverrides",
                schema: "CQRS",
                newName: "TenantMenuOverrides");

            migrationBuilder.RenameTable(
                name: "SentEmailLogs",
                schema: "CQRS",
                newName: "SentEmailLogs");

            migrationBuilder.RenameTable(
                name: "Roles",
                schema: "CQRS",
                newName: "Roles");

            migrationBuilder.RenameTable(
                name: "RolePermissions",
                schema: "CQRS",
                newName: "RolePermissions");

            migrationBuilder.RenameTable(
                name: "RoleMenuItems",
                schema: "CQRS",
                newName: "RoleMenuItems");

            migrationBuilder.RenameTable(
                name: "RefreshTokens",
                schema: "CQRS",
                newName: "RefreshTokens");

            migrationBuilder.RenameTable(
                name: "Permissions",
                schema: "CQRS",
                newName: "Permissions");

            migrationBuilder.RenameTable(
                name: "OtpCodes",
                schema: "CQRS",
                newName: "OtpCodes");

            migrationBuilder.RenameTable(
                name: "NotificationPreferences",
                schema: "CQRS",
                newName: "NotificationPreferences");

            migrationBuilder.RenameTable(
                name: "MessageTemplates",
                schema: "CQRS",
                newName: "MessageTemplates");

            migrationBuilder.RenameTable(
                name: "MenuItems",
                schema: "CQRS",
                newName: "MenuItems");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                schema: "CQRS",
                newName: "AuditLogs");

            migrationBuilder.RenameTable(
                name: "AdminUserGroups",
                schema: "CQRS",
                newName: "AdminUserGroups");

            migrationBuilder.RenameTable(
                name: "Admins",
                schema: "CQRS",
                newName: "Admins");

            migrationBuilder.RenameTable(
                name: "AdminRoles",
                schema: "CQRS",
                newName: "AdminRoles");
        }
    }
}
