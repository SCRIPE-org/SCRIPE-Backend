using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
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
                name: "users",
                newName: "users",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "user_notifications",
                newName: "user_notifications",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "user_groups",
                newName: "user_groups",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "user_group_roles",
                newName: "user_group_roles",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "user_group_restrictions",
                newName: "user_group_restrictions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "tenants",
                newName: "tenants",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "tenant_settings",
                newName: "tenant_settings",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "tenant_permissions",
                newName: "tenant_permissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "tenant_menu_overrides",
                newName: "tenant_menu_overrides",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "sent_email_logs",
                newName: "sent_email_logs",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "roles",
                newName: "roles",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "role_permissions",
                newName: "role_permissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "role_menu_items",
                newName: "role_menu_items",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "refresh_tokens",
                newName: "refresh_tokens",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "permissions",
                newName: "permissions",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "otp_codes",
                newName: "otp_codes",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "notification_preferences",
                newName: "notification_preferences",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "message_templates",
                newName: "message_templates",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "menu_items",
                newName: "menu_items",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "audit_logs",
                newName: "audit_logs",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "admins",
                newName: "admins",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "admin_user_groups",
                newName: "admin_user_groups",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "admin_roles",
                newName: "admin_roles",
                newSchema: "CQRS");

            migrationBuilder.AddColumn<string>(
                name: "required_module",
                schema: "CQRS",
                table: "permissions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_permissions_required_module",
                schema: "CQRS",
                table: "permissions",
                column: "required_module");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_permissions_required_module",
                schema: "CQRS",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "required_module",
                schema: "CQRS",
                table: "permissions");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                schema: "CQRS",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                schema: "CQRS",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "users",
                schema: "CQRS",
                newName: "users");

            migrationBuilder.RenameTable(
                name: "user_notifications",
                schema: "CQRS",
                newName: "user_notifications");

            migrationBuilder.RenameTable(
                name: "user_groups",
                schema: "CQRS",
                newName: "user_groups");

            migrationBuilder.RenameTable(
                name: "user_group_roles",
                schema: "CQRS",
                newName: "user_group_roles");

            migrationBuilder.RenameTable(
                name: "user_group_restrictions",
                schema: "CQRS",
                newName: "user_group_restrictions");

            migrationBuilder.RenameTable(
                name: "tenants",
                schema: "CQRS",
                newName: "tenants");

            migrationBuilder.RenameTable(
                name: "tenant_settings",
                schema: "CQRS",
                newName: "tenant_settings");

            migrationBuilder.RenameTable(
                name: "tenant_permissions",
                schema: "CQRS",
                newName: "tenant_permissions");

            migrationBuilder.RenameTable(
                name: "tenant_menu_overrides",
                schema: "CQRS",
                newName: "tenant_menu_overrides");

            migrationBuilder.RenameTable(
                name: "sent_email_logs",
                schema: "CQRS",
                newName: "sent_email_logs");

            migrationBuilder.RenameTable(
                name: "roles",
                schema: "CQRS",
                newName: "roles");

            migrationBuilder.RenameTable(
                name: "role_permissions",
                schema: "CQRS",
                newName: "role_permissions");

            migrationBuilder.RenameTable(
                name: "role_menu_items",
                schema: "CQRS",
                newName: "role_menu_items");

            migrationBuilder.RenameTable(
                name: "refresh_tokens",
                schema: "CQRS",
                newName: "refresh_tokens");

            migrationBuilder.RenameTable(
                name: "permissions",
                schema: "CQRS",
                newName: "permissions");

            migrationBuilder.RenameTable(
                name: "otp_codes",
                schema: "CQRS",
                newName: "otp_codes");

            migrationBuilder.RenameTable(
                name: "notification_preferences",
                schema: "CQRS",
                newName: "notification_preferences");

            migrationBuilder.RenameTable(
                name: "message_templates",
                schema: "CQRS",
                newName: "message_templates");

            migrationBuilder.RenameTable(
                name: "menu_items",
                schema: "CQRS",
                newName: "menu_items");

            migrationBuilder.RenameTable(
                name: "audit_logs",
                schema: "CQRS",
                newName: "audit_logs");

            migrationBuilder.RenameTable(
                name: "admins",
                schema: "CQRS",
                newName: "admins");

            migrationBuilder.RenameTable(
                name: "admin_user_groups",
                schema: "CQRS",
                newName: "admin_user_groups");

            migrationBuilder.RenameTable(
                name: "admin_roles",
                schema: "CQRS",
                newName: "admin_roles");
        }
    }
}
