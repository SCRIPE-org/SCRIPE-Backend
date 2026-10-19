using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class IdentityEnforceModuleSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.RenameTable(
                name: "Workspaces",
                newName: "Workspaces",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "WebAuthnChallenges",
                newName: "WebAuthnChallenges",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "Users",
                newName: "Users",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "UserNotifications",
                newName: "UserNotifications",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "UserGroups",
                newName: "UserGroups",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "UserGroupRoles",
                newName: "UserGroupRoles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "UserGroupRestrictions",
                newName: "UserGroupRestrictions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "ThemeApplyLogs",
                newName: "ThemeApplyLogs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantThemeFavorites",
                newName: "TenantThemeFavorites",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantSettings",
                newName: "TenantSettings",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "Tenants",
                newName: "Tenants",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantPermissions",
                newName: "TenantPermissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantMenuOverrides",
                newName: "TenantMenuOverrides",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantMemberships",
                newName: "TenantMemberships",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "TenantDomain",
                newName: "TenantDomain",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "SystemSettings",
                newName: "SystemSettings",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "SignupSessions",
                newName: "SignupSessions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "SettingsAuditLogs",
                newName: "SettingsAuditLogs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "ScopeGrants",
                newName: "ScopeGrants",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "Roles",
                newName: "Roles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "RolePermissions",
                newName: "RolePermissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "RoleMenuItems",
                newName: "RoleMenuItems",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "RefreshTokens",
                newName: "RefreshTokens",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "QrLoginSessions",
                newName: "QrLoginSessions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "Permissions",
                newName: "Permissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OutboxMessages",
                newName: "OutboxMessages",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OtpCodes",
                newName: "OtpCodes",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OperationalScopeGrants",
                newName: "OperationalScopeGrants",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OpenIddictTokens",
                newName: "OpenIddictTokens",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OpenIddictScopes",
                newName: "OpenIddictScopes",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OpenIddictAuthorizations",
                newName: "OpenIddictAuthorizations",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OpenIddictApplications",
                newName: "OpenIddictApplications",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "OAuthApplications",
                newName: "OAuthApplications",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "NotificationPreferences",
                newName: "NotificationPreferences",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "MenuItems",
                newName: "MenuItems",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "LoginThemes",
                newName: "LoginThemes",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "LoginThemePurchases",
                newName: "LoginThemePurchases",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "InboxMessages",
                newName: "InboxMessages",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "IdentityProviders",
                newName: "IdentityProviders",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "ExternalLogins",
                newName: "ExternalLogins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "DeviceRegistrations",
                newName: "DeviceRegistrations",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "DashboardPresets",
                newName: "DashboardPresets",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                newName: "AuditLogs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "AdminWorkspacePins",
                newName: "AdminWorkspacePins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "AdminUserGroups",
                newName: "AdminUserGroups",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "Admins",
                newName: "Admins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "AdminRoles",
                newName: "AdminRoles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "AdminPasskeys",
                newName: "AdminPasskeys",
                newSchema: "identity");

            migrationBuilder.RenameIndex(
                name: "IX_OutboxMessages_ProcessedOn",
                schema: "identity",
                table: "OutboxMessages",
                newName: "IX_identity_OutboxMessages_ProcessedOn");

            migrationBuilder.RenameIndex(
                name: "IX_InboxMessages_ProcessedOn",
                schema: "identity",
                table: "InboxMessages",
                newName: "IX_identity_InboxMessages_ProcessedOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "Workspaces",
                schema: "identity",
                newName: "Workspaces");

            migrationBuilder.RenameTable(
                name: "WebAuthnChallenges",
                schema: "identity",
                newName: "WebAuthnChallenges");

            migrationBuilder.RenameTable(
                name: "Users",
                schema: "identity",
                newName: "Users");

            migrationBuilder.RenameTable(
                name: "UserNotifications",
                schema: "identity",
                newName: "UserNotifications");

            migrationBuilder.RenameTable(
                name: "UserGroups",
                schema: "identity",
                newName: "UserGroups");

            migrationBuilder.RenameTable(
                name: "UserGroupRoles",
                schema: "identity",
                newName: "UserGroupRoles");

            migrationBuilder.RenameTable(
                name: "UserGroupRestrictions",
                schema: "identity",
                newName: "UserGroupRestrictions");

            migrationBuilder.RenameTable(
                name: "ThemeApplyLogs",
                schema: "identity",
                newName: "ThemeApplyLogs");

            migrationBuilder.RenameTable(
                name: "TenantThemeFavorites",
                schema: "identity",
                newName: "TenantThemeFavorites");

            migrationBuilder.RenameTable(
                name: "TenantSettings",
                schema: "identity",
                newName: "TenantSettings");

            migrationBuilder.RenameTable(
                name: "Tenants",
                schema: "identity",
                newName: "Tenants");

            migrationBuilder.RenameTable(
                name: "TenantPermissions",
                schema: "identity",
                newName: "TenantPermissions");

            migrationBuilder.RenameTable(
                name: "TenantMenuOverrides",
                schema: "identity",
                newName: "TenantMenuOverrides");

            migrationBuilder.RenameTable(
                name: "TenantMemberships",
                schema: "identity",
                newName: "TenantMemberships");

            migrationBuilder.RenameTable(
                name: "TenantDomain",
                schema: "identity",
                newName: "TenantDomain");

            migrationBuilder.RenameTable(
                name: "SystemSettings",
                schema: "identity",
                newName: "SystemSettings");

            migrationBuilder.RenameTable(
                name: "SignupSessions",
                schema: "identity",
                newName: "SignupSessions");

            migrationBuilder.RenameTable(
                name: "SettingsAuditLogs",
                schema: "identity",
                newName: "SettingsAuditLogs");

            migrationBuilder.RenameTable(
                name: "ScopeGrants",
                schema: "identity",
                newName: "ScopeGrants");

            migrationBuilder.RenameTable(
                name: "Roles",
                schema: "identity",
                newName: "Roles");

            migrationBuilder.RenameTable(
                name: "RolePermissions",
                schema: "identity",
                newName: "RolePermissions");

            migrationBuilder.RenameTable(
                name: "RoleMenuItems",
                schema: "identity",
                newName: "RoleMenuItems");

            migrationBuilder.RenameTable(
                name: "RefreshTokens",
                schema: "identity",
                newName: "RefreshTokens");

            migrationBuilder.RenameTable(
                name: "QrLoginSessions",
                schema: "identity",
                newName: "QrLoginSessions");

            migrationBuilder.RenameTable(
                name: "Permissions",
                schema: "identity",
                newName: "Permissions");

            migrationBuilder.RenameTable(
                name: "OutboxMessages",
                schema: "identity",
                newName: "OutboxMessages");

            migrationBuilder.RenameTable(
                name: "OtpCodes",
                schema: "identity",
                newName: "OtpCodes");

            migrationBuilder.RenameTable(
                name: "OperationalScopeGrants",
                schema: "identity",
                newName: "OperationalScopeGrants");

            migrationBuilder.RenameTable(
                name: "OpenIddictTokens",
                schema: "identity",
                newName: "OpenIddictTokens");

            migrationBuilder.RenameTable(
                name: "OpenIddictScopes",
                schema: "identity",
                newName: "OpenIddictScopes");

            migrationBuilder.RenameTable(
                name: "OpenIddictAuthorizations",
                schema: "identity",
                newName: "OpenIddictAuthorizations");

            migrationBuilder.RenameTable(
                name: "OpenIddictApplications",
                schema: "identity",
                newName: "OpenIddictApplications");

            migrationBuilder.RenameTable(
                name: "OAuthApplications",
                schema: "identity",
                newName: "OAuthApplications");

            migrationBuilder.RenameTable(
                name: "NotificationPreferences",
                schema: "identity",
                newName: "NotificationPreferences");

            migrationBuilder.RenameTable(
                name: "MenuItems",
                schema: "identity",
                newName: "MenuItems");

            migrationBuilder.RenameTable(
                name: "LoginThemes",
                schema: "identity",
                newName: "LoginThemes");

            migrationBuilder.RenameTable(
                name: "LoginThemePurchases",
                schema: "identity",
                newName: "LoginThemePurchases");

            migrationBuilder.RenameTable(
                name: "InboxMessages",
                schema: "identity",
                newName: "InboxMessages");

            migrationBuilder.RenameTable(
                name: "IdentityProviders",
                schema: "identity",
                newName: "IdentityProviders");

            migrationBuilder.RenameTable(
                name: "ExternalLogins",
                schema: "identity",
                newName: "ExternalLogins");

            migrationBuilder.RenameTable(
                name: "DeviceRegistrations",
                schema: "identity",
                newName: "DeviceRegistrations");

            migrationBuilder.RenameTable(
                name: "DashboardPresets",
                schema: "identity",
                newName: "DashboardPresets");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                schema: "identity",
                newName: "AuditLogs");

            migrationBuilder.RenameTable(
                name: "AdminWorkspacePins",
                schema: "identity",
                newName: "AdminWorkspacePins");

            migrationBuilder.RenameTable(
                name: "AdminUserGroups",
                schema: "identity",
                newName: "AdminUserGroups");

            migrationBuilder.RenameTable(
                name: "Admins",
                schema: "identity",
                newName: "Admins");

            migrationBuilder.RenameTable(
                name: "AdminRoles",
                schema: "identity",
                newName: "AdminRoles");

            migrationBuilder.RenameTable(
                name: "AdminPasskeys",
                schema: "identity",
                newName: "AdminPasskeys");

            migrationBuilder.RenameIndex(
                name: "IX_identity_OutboxMessages_ProcessedOn",
                table: "OutboxMessages",
                newName: "IX_OutboxMessages_ProcessedOn");

            migrationBuilder.RenameIndex(
                name: "IX_identity_InboxMessages_ProcessedOn",
                table: "InboxMessages",
                newName: "IX_InboxMessages_ProcessedOn");
        }
    }
}
