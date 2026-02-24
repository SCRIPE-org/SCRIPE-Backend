using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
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
                name: "USERS",
                newName: "USERS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "USERNOTIFICATIONS",
                newName: "USERNOTIFICATIONS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "USERGROUPS",
                newName: "USERGROUPS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "USERGROUPROLES",
                newName: "USERGROUPROLES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "USERGROUPRESTRICTIONS",
                newName: "USERGROUPRESTRICTIONS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TENANTSETTINGS",
                newName: "TENANTSETTINGS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TENANTS",
                newName: "TENANTS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TENANTPERMISSIONS",
                newName: "TENANTPERMISSIONS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "TENANTMENUOVERRIDES",
                newName: "TENANTMENUOVERRIDES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "SENTEMAILLOGS",
                newName: "SENTEMAILLOGS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ROLES",
                newName: "ROLES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ROLEPERMISSIONS",
                newName: "ROLEPERMISSIONS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ROLEMENUITEMS",
                newName: "ROLEMENUITEMS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "REFRESHTOKENS",
                newName: "REFRESHTOKENS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "PERMISSIONS",
                newName: "PERMISSIONS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "OTPCODES",
                newName: "OTPCODES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "NOTIFICATIONPREFERENCES",
                newName: "NOTIFICATIONPREFERENCES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "MESSAGETEMPLATES",
                newName: "MESSAGETEMPLATES",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "MENUITEMS",
                newName: "MENUITEMS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "AUDITLOGS",
                newName: "AUDITLOGS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ADMINUSERGROUPS",
                newName: "ADMINUSERGROUPS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ADMINS",
                newName: "ADMINS",
                newSchema: "CQRS");

            migrationBuilder.RenameTable(
                name: "ADMINROLES",
                newName: "ADMINROLES",
                newSchema: "CQRS");

            migrationBuilder.AddColumn<string>(
                name: "REQUIREDMODULE",
                schema: "CQRS",
                table: "PERMISSIONS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIREDMODULE",
                schema: "CQRS",
                table: "PERMISSIONS",
                column: "REQUIREDMODULE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PERMISSIONS_REQUIREDMODULE",
                schema: "CQRS",
                table: "PERMISSIONS");

            migrationBuilder.DropColumn(
                name: "REQUIREDMODULE",
                schema: "CQRS",
                table: "PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                schema: "CQRS",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                schema: "CQRS",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "USERS",
                schema: "CQRS",
                newName: "USERS");

            migrationBuilder.RenameTable(
                name: "USERNOTIFICATIONS",
                schema: "CQRS",
                newName: "USERNOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "USERGROUPS",
                schema: "CQRS",
                newName: "USERGROUPS");

            migrationBuilder.RenameTable(
                name: "USERGROUPROLES",
                schema: "CQRS",
                newName: "USERGROUPROLES");

            migrationBuilder.RenameTable(
                name: "USERGROUPRESTRICTIONS",
                schema: "CQRS",
                newName: "USERGROUPRESTRICTIONS");

            migrationBuilder.RenameTable(
                name: "TENANTSETTINGS",
                schema: "CQRS",
                newName: "TENANTSETTINGS");

            migrationBuilder.RenameTable(
                name: "TENANTS",
                schema: "CQRS",
                newName: "TENANTS");

            migrationBuilder.RenameTable(
                name: "TENANTPERMISSIONS",
                schema: "CQRS",
                newName: "TENANTPERMISSIONS");

            migrationBuilder.RenameTable(
                name: "TENANTMENUOVERRIDES",
                schema: "CQRS",
                newName: "TENANTMENUOVERRIDES");

            migrationBuilder.RenameTable(
                name: "SENTEMAILLOGS",
                schema: "CQRS",
                newName: "SENTEMAILLOGS");

            migrationBuilder.RenameTable(
                name: "ROLES",
                schema: "CQRS",
                newName: "ROLES");

            migrationBuilder.RenameTable(
                name: "ROLEPERMISSIONS",
                schema: "CQRS",
                newName: "ROLEPERMISSIONS");

            migrationBuilder.RenameTable(
                name: "ROLEMENUITEMS",
                schema: "CQRS",
                newName: "ROLEMENUITEMS");

            migrationBuilder.RenameTable(
                name: "REFRESHTOKENS",
                schema: "CQRS",
                newName: "REFRESHTOKENS");

            migrationBuilder.RenameTable(
                name: "PERMISSIONS",
                schema: "CQRS",
                newName: "PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "OTPCODES",
                schema: "CQRS",
                newName: "OTPCODES");

            migrationBuilder.RenameTable(
                name: "NOTIFICATIONPREFERENCES",
                schema: "CQRS",
                newName: "NOTIFICATIONPREFERENCES");

            migrationBuilder.RenameTable(
                name: "MESSAGETEMPLATES",
                schema: "CQRS",
                newName: "MESSAGETEMPLATES");

            migrationBuilder.RenameTable(
                name: "MENUITEMS",
                schema: "CQRS",
                newName: "MENUITEMS");

            migrationBuilder.RenameTable(
                name: "AUDITLOGS",
                schema: "CQRS",
                newName: "AUDITLOGS");

            migrationBuilder.RenameTable(
                name: "ADMINUSERGROUPS",
                schema: "CQRS",
                newName: "ADMINUSERGROUPS");

            migrationBuilder.RenameTable(
                name: "ADMINS",
                schema: "CQRS",
                newName: "ADMINS");

            migrationBuilder.RenameTable(
                name: "ADMINROLES",
                schema: "CQRS",
                newName: "ADMINROLES");
        }
    }
}
