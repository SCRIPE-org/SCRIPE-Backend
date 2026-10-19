using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class IdentityEnforceModuleSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "WORKSPACES",
                newName: "WORKSPACES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "WEB_AUTHN_CHALLENGES",
                newName: "WEB_AUTHN_CHALLENGES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "USERS",
                newName: "USERS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "USER_NOTIFICATIONS",
                newName: "USER_NOTIFICATIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "USER_GROUPS",
                newName: "USER_GROUPS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_ROLES",
                newName: "USER_GROUP_ROLES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_RESTRICTIONS",
                newName: "USER_GROUP_RESTRICTIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "THEME_APPLY_LOGS",
                newName: "THEME_APPLY_LOGS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANTS",
                newName: "TENANTS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_THEME_FAVORITES",
                newName: "TENANT_THEME_FAVORITES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_SETTINGS",
                newName: "TENANT_SETTINGS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_PERMISSIONS",
                newName: "TENANT_PERMISSIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_MENU_OVERRIDES",
                newName: "TENANT_MENU_OVERRIDES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_MEMBERSHIPS",
                newName: "TENANT_MEMBERSHIPS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "TENANT_DOMAIN",
                newName: "TENANT_DOMAIN",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "SYSTEM_SETTINGS",
                newName: "SYSTEM_SETTINGS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "SIGNUP_SESSIONS",
                newName: "SIGNUP_SESSIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "SETTINGS_AUDIT_LOGS",
                newName: "SETTINGS_AUDIT_LOGS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "SCOPE_GRANTS",
                newName: "SCOPE_GRANTS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ROLES",
                newName: "ROLES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ROLE_PERMISSIONS",
                newName: "ROLE_PERMISSIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ROLE_MENU_ITEMS",
                newName: "ROLE_MENU_ITEMS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "REFRESH_TOKENS",
                newName: "REFRESH_TOKENS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "QR_LOGIN_SESSIONS",
                newName: "QR_LOGIN_SESSIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "PERMISSIONS",
                newName: "PERMISSIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                newName: "OUTBOX_MESSAGES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OTP_CODES",
                newName: "OTP_CODES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                newName: "OPERATIONAL_SCOPE_GRANTS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OpenIddictTokens",
                newName: "OpenIddictTokens",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OpenIddictScopes",
                newName: "OpenIddictScopes",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OpenIddictAuthorizations",
                newName: "OpenIddictAuthorizations",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "OpenIddictApplications",
                newName: "OpenIddictApplications",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "O_AUTH_APPLICATIONS",
                newName: "O_AUTH_APPLICATIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "NOTIFICATION_PREFERENCES",
                newName: "NOTIFICATION_PREFERENCES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "MENU_ITEMS",
                newName: "MENU_ITEMS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEMES",
                newName: "LOGIN_THEMES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEME_PURCHASES",
                newName: "LOGIN_THEME_PURCHASES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                newName: "INBOX_MESSAGES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "IDENTITY_PROVIDERS",
                newName: "IDENTITY_PROVIDERS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "EXTERNAL_LOGINS",
                newName: "EXTERNAL_LOGINS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "DEVICE_REGISTRATIONS",
                newName: "DEVICE_REGISTRATIONS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "DASHBOARD_PRESETS",
                newName: "DASHBOARD_PRESETS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "AUDIT_LOGS",
                newName: "AUDIT_LOGS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ADMINS",
                newName: "ADMINS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ADMIN_WORKSPACE_PINS",
                newName: "ADMIN_WORKSPACE_PINS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ADMIN_USER_GROUPS",
                newName: "ADMIN_USER_GROUPS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ADMIN_ROLES",
                newName: "ADMIN_ROLES",
                newSchema: "IDENTITY");

            migrationBuilder.RenameTable(
                name: "ADMIN_PASSKEYS",
                newName: "ADMIN_PASSKEYS",
                newSchema: "IDENTITY");

            migrationBuilder.RenameIndex(
                name: "IX_OutboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "OUTBOX_MESSAGES",
                newName: "IX_IDENTITY_OutboxMessages_ProcessedOn");

            migrationBuilder.RenameIndex(
                name: "IX_InboxMessages_ProcessedOn",
                schema: "IDENTITY",
                table: "INBOX_MESSAGES",
                newName: "IX_IDENTITY_InboxMessages_ProcessedOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "WORKSPACES",
                schema: "IDENTITY",
                newName: "WORKSPACES");

            migrationBuilder.RenameTable(
                name: "WEB_AUTHN_CHALLENGES",
                schema: "IDENTITY",
                newName: "WEB_AUTHN_CHALLENGES");

            migrationBuilder.RenameTable(
                name: "USERS",
                schema: "IDENTITY",
                newName: "USERS");

            migrationBuilder.RenameTable(
                name: "USER_NOTIFICATIONS",
                schema: "IDENTITY",
                newName: "USER_NOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "USER_GROUPS",
                schema: "IDENTITY",
                newName: "USER_GROUPS");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_ROLES",
                schema: "IDENTITY",
                newName: "USER_GROUP_ROLES");

            migrationBuilder.RenameTable(
                name: "USER_GROUP_RESTRICTIONS",
                schema: "IDENTITY",
                newName: "USER_GROUP_RESTRICTIONS");

            migrationBuilder.RenameTable(
                name: "THEME_APPLY_LOGS",
                schema: "IDENTITY",
                newName: "THEME_APPLY_LOGS");

            migrationBuilder.RenameTable(
                name: "TENANTS",
                schema: "IDENTITY",
                newName: "TENANTS");

            migrationBuilder.RenameTable(
                name: "TENANT_THEME_FAVORITES",
                schema: "IDENTITY",
                newName: "TENANT_THEME_FAVORITES");

            migrationBuilder.RenameTable(
                name: "TENANT_SETTINGS",
                schema: "IDENTITY",
                newName: "TENANT_SETTINGS");

            migrationBuilder.RenameTable(
                name: "TENANT_PERMISSIONS",
                schema: "IDENTITY",
                newName: "TENANT_PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "TENANT_MENU_OVERRIDES",
                schema: "IDENTITY",
                newName: "TENANT_MENU_OVERRIDES");

            migrationBuilder.RenameTable(
                name: "TENANT_MEMBERSHIPS",
                schema: "IDENTITY",
                newName: "TENANT_MEMBERSHIPS");

            migrationBuilder.RenameTable(
                name: "TENANT_DOMAIN",
                schema: "IDENTITY",
                newName: "TENANT_DOMAIN");

            migrationBuilder.RenameTable(
                name: "SYSTEM_SETTINGS",
                schema: "IDENTITY",
                newName: "SYSTEM_SETTINGS");

            migrationBuilder.RenameTable(
                name: "SIGNUP_SESSIONS",
                schema: "IDENTITY",
                newName: "SIGNUP_SESSIONS");

            migrationBuilder.RenameTable(
                name: "SETTINGS_AUDIT_LOGS",
                schema: "IDENTITY",
                newName: "SETTINGS_AUDIT_LOGS");

            migrationBuilder.RenameTable(
                name: "SCOPE_GRANTS",
                schema: "IDENTITY",
                newName: "SCOPE_GRANTS");

            migrationBuilder.RenameTable(
                name: "ROLES",
                schema: "IDENTITY",
                newName: "ROLES");

            migrationBuilder.RenameTable(
                name: "ROLE_PERMISSIONS",
                schema: "IDENTITY",
                newName: "ROLE_PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "ROLE_MENU_ITEMS",
                schema: "IDENTITY",
                newName: "ROLE_MENU_ITEMS");

            migrationBuilder.RenameTable(
                name: "REFRESH_TOKENS",
                schema: "IDENTITY",
                newName: "REFRESH_TOKENS");

            migrationBuilder.RenameTable(
                name: "QR_LOGIN_SESSIONS",
                schema: "IDENTITY",
                newName: "QR_LOGIN_SESSIONS");

            migrationBuilder.RenameTable(
                name: "PERMISSIONS",
                schema: "IDENTITY",
                newName: "PERMISSIONS");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY",
                newName: "OUTBOX_MESSAGES");

            migrationBuilder.RenameTable(
                name: "OTP_CODES",
                schema: "IDENTITY",
                newName: "OTP_CODES");

            migrationBuilder.RenameTable(
                name: "OPERATIONAL_SCOPE_GRANTS",
                schema: "IDENTITY",
                newName: "OPERATIONAL_SCOPE_GRANTS");

            migrationBuilder.RenameTable(
                name: "OpenIddictTokens",
                schema: "IDENTITY",
                newName: "OpenIddictTokens");

            migrationBuilder.RenameTable(
                name: "OpenIddictScopes",
                schema: "IDENTITY",
                newName: "OpenIddictScopes");

            migrationBuilder.RenameTable(
                name: "OpenIddictAuthorizations",
                schema: "IDENTITY",
                newName: "OpenIddictAuthorizations");

            migrationBuilder.RenameTable(
                name: "OpenIddictApplications",
                schema: "IDENTITY",
                newName: "OpenIddictApplications");

            migrationBuilder.RenameTable(
                name: "O_AUTH_APPLICATIONS",
                schema: "IDENTITY",
                newName: "O_AUTH_APPLICATIONS");

            migrationBuilder.RenameTable(
                name: "NOTIFICATION_PREFERENCES",
                schema: "IDENTITY",
                newName: "NOTIFICATION_PREFERENCES");

            migrationBuilder.RenameTable(
                name: "MENU_ITEMS",
                schema: "IDENTITY",
                newName: "MENU_ITEMS");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEMES",
                schema: "IDENTITY",
                newName: "LOGIN_THEMES");

            migrationBuilder.RenameTable(
                name: "LOGIN_THEME_PURCHASES",
                schema: "IDENTITY",
                newName: "LOGIN_THEME_PURCHASES");

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                schema: "IDENTITY",
                newName: "INBOX_MESSAGES");

            migrationBuilder.RenameTable(
                name: "IDENTITY_PROVIDERS",
                schema: "IDENTITY",
                newName: "IDENTITY_PROVIDERS");

            migrationBuilder.RenameTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY",
                newName: "EXTERNAL_LOGINS");

            migrationBuilder.RenameTable(
                name: "DEVICE_REGISTRATIONS",
                schema: "IDENTITY",
                newName: "DEVICE_REGISTRATIONS");

            migrationBuilder.RenameTable(
                name: "DASHBOARD_PRESETS",
                schema: "IDENTITY",
                newName: "DASHBOARD_PRESETS");

            migrationBuilder.RenameTable(
                name: "AUDIT_LOGS",
                schema: "IDENTITY",
                newName: "AUDIT_LOGS");

            migrationBuilder.RenameTable(
                name: "ADMINS",
                schema: "IDENTITY",
                newName: "ADMINS");

            migrationBuilder.RenameTable(
                name: "ADMIN_WORKSPACE_PINS",
                schema: "IDENTITY",
                newName: "ADMIN_WORKSPACE_PINS");

            migrationBuilder.RenameTable(
                name: "ADMIN_USER_GROUPS",
                schema: "IDENTITY",
                newName: "ADMIN_USER_GROUPS");

            migrationBuilder.RenameTable(
                name: "ADMIN_ROLES",
                schema: "IDENTITY",
                newName: "ADMIN_ROLES");

            migrationBuilder.RenameTable(
                name: "ADMIN_PASSKEYS",
                schema: "IDENTITY",
                newName: "ADMIN_PASSKEYS");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_OutboxMessages_ProcessedOn",
                table: "OUTBOX_MESSAGES",
                newName: "IX_OutboxMessages_ProcessedOn");

            migrationBuilder.RenameIndex(
                name: "IX_IDENTITY_InboxMessages_ProcessedOn",
                table: "INBOX_MESSAGES",
                newName: "IX_InboxMessages_ProcessedOn");
        }
    }
}
