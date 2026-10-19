using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.RenameTable(
                name: "workspaces",
                newName: "workspaces",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "web_authn_challenges",
                newName: "web_authn_challenges",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "users",
                newName: "users",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "user_notifications",
                newName: "user_notifications",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "user_groups",
                newName: "user_groups",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "user_group_roles",
                newName: "user_group_roles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "user_group_restrictions",
                newName: "user_group_restrictions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "theme_apply_logs",
                newName: "theme_apply_logs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenants",
                newName: "tenants",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_theme_favorites",
                newName: "tenant_theme_favorites",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_settings",
                newName: "tenant_settings",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_permissions",
                newName: "tenant_permissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_menu_overrides",
                newName: "tenant_menu_overrides",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_memberships",
                newName: "tenant_memberships",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "tenant_domain",
                newName: "tenant_domain",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "system_settings",
                newName: "system_settings",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "signup_sessions",
                newName: "signup_sessions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "settings_audit_logs",
                newName: "settings_audit_logs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "scope_grants",
                newName: "scope_grants",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "roles",
                newName: "roles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "role_permissions",
                newName: "role_permissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "role_menu_items",
                newName: "role_menu_items",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "refresh_tokens",
                newName: "refresh_tokens",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "qr_login_sessions",
                newName: "qr_login_sessions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "permissions",
                newName: "permissions",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "otp_codes",
                newName: "otp_codes",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "operational_scope_grants",
                newName: "operational_scope_grants",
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
                name: "o_auth_applications",
                newName: "o_auth_applications",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "notification_preferences",
                newName: "notification_preferences",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "menu_items",
                newName: "menu_items",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "login_themes",
                newName: "login_themes",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "login_theme_purchases",
                newName: "login_theme_purchases",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "identity_providers",
                newName: "identity_providers",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "external_logins",
                newName: "external_logins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "device_registrations",
                newName: "device_registrations",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "dashboard_presets",
                newName: "dashboard_presets",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "audit_logs",
                newName: "audit_logs",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "admins",
                newName: "admins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "admin_workspace_pins",
                newName: "admin_workspace_pins",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "admin_user_groups",
                newName: "admin_user_groups",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "admin_roles",
                newName: "admin_roles",
                newSchema: "identity");

            migrationBuilder.RenameTable(
                name: "admin_passkeys",
                newName: "admin_passkeys",
                newSchema: "identity");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "workspaces",
                schema: "identity",
                newName: "workspaces");

            migrationBuilder.RenameTable(
                name: "web_authn_challenges",
                schema: "identity",
                newName: "web_authn_challenges");

            migrationBuilder.RenameTable(
                name: "users",
                schema: "identity",
                newName: "users");

            migrationBuilder.RenameTable(
                name: "user_notifications",
                schema: "identity",
                newName: "user_notifications");

            migrationBuilder.RenameTable(
                name: "user_groups",
                schema: "identity",
                newName: "user_groups");

            migrationBuilder.RenameTable(
                name: "user_group_roles",
                schema: "identity",
                newName: "user_group_roles");

            migrationBuilder.RenameTable(
                name: "user_group_restrictions",
                schema: "identity",
                newName: "user_group_restrictions");

            migrationBuilder.RenameTable(
                name: "theme_apply_logs",
                schema: "identity",
                newName: "theme_apply_logs");

            migrationBuilder.RenameTable(
                name: "tenants",
                schema: "identity",
                newName: "tenants");

            migrationBuilder.RenameTable(
                name: "tenant_theme_favorites",
                schema: "identity",
                newName: "tenant_theme_favorites");

            migrationBuilder.RenameTable(
                name: "tenant_settings",
                schema: "identity",
                newName: "tenant_settings");

            migrationBuilder.RenameTable(
                name: "tenant_permissions",
                schema: "identity",
                newName: "tenant_permissions");

            migrationBuilder.RenameTable(
                name: "tenant_menu_overrides",
                schema: "identity",
                newName: "tenant_menu_overrides");

            migrationBuilder.RenameTable(
                name: "tenant_memberships",
                schema: "identity",
                newName: "tenant_memberships");

            migrationBuilder.RenameTable(
                name: "tenant_domain",
                schema: "identity",
                newName: "tenant_domain");

            migrationBuilder.RenameTable(
                name: "system_settings",
                schema: "identity",
                newName: "system_settings");

            migrationBuilder.RenameTable(
                name: "signup_sessions",
                schema: "identity",
                newName: "signup_sessions");

            migrationBuilder.RenameTable(
                name: "settings_audit_logs",
                schema: "identity",
                newName: "settings_audit_logs");

            migrationBuilder.RenameTable(
                name: "scope_grants",
                schema: "identity",
                newName: "scope_grants");

            migrationBuilder.RenameTable(
                name: "roles",
                schema: "identity",
                newName: "roles");

            migrationBuilder.RenameTable(
                name: "role_permissions",
                schema: "identity",
                newName: "role_permissions");

            migrationBuilder.RenameTable(
                name: "role_menu_items",
                schema: "identity",
                newName: "role_menu_items");

            migrationBuilder.RenameTable(
                name: "refresh_tokens",
                schema: "identity",
                newName: "refresh_tokens");

            migrationBuilder.RenameTable(
                name: "qr_login_sessions",
                schema: "identity",
                newName: "qr_login_sessions");

            migrationBuilder.RenameTable(
                name: "permissions",
                schema: "identity",
                newName: "permissions");

            migrationBuilder.RenameTable(
                name: "otp_codes",
                schema: "identity",
                newName: "otp_codes");

            migrationBuilder.RenameTable(
                name: "operational_scope_grants",
                schema: "identity",
                newName: "operational_scope_grants");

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
                name: "o_auth_applications",
                schema: "identity",
                newName: "o_auth_applications");

            migrationBuilder.RenameTable(
                name: "notification_preferences",
                schema: "identity",
                newName: "notification_preferences");

            migrationBuilder.RenameTable(
                name: "menu_items",
                schema: "identity",
                newName: "menu_items");

            migrationBuilder.RenameTable(
                name: "login_themes",
                schema: "identity",
                newName: "login_themes");

            migrationBuilder.RenameTable(
                name: "login_theme_purchases",
                schema: "identity",
                newName: "login_theme_purchases");

            migrationBuilder.RenameTable(
                name: "identity_providers",
                schema: "identity",
                newName: "identity_providers");

            migrationBuilder.RenameTable(
                name: "external_logins",
                schema: "identity",
                newName: "external_logins");

            migrationBuilder.RenameTable(
                name: "device_registrations",
                schema: "identity",
                newName: "device_registrations");

            migrationBuilder.RenameTable(
                name: "dashboard_presets",
                schema: "identity",
                newName: "dashboard_presets");

            migrationBuilder.RenameTable(
                name: "audit_logs",
                schema: "identity",
                newName: "audit_logs");

            migrationBuilder.RenameTable(
                name: "admins",
                schema: "identity",
                newName: "admins");

            migrationBuilder.RenameTable(
                name: "admin_workspace_pins",
                schema: "identity",
                newName: "admin_workspace_pins");

            migrationBuilder.RenameTable(
                name: "admin_user_groups",
                schema: "identity",
                newName: "admin_user_groups");

            migrationBuilder.RenameTable(
                name: "admin_roles",
                schema: "identity",
                newName: "admin_roles");

            migrationBuilder.RenameTable(
                name: "admin_passkeys",
                schema: "identity",
                newName: "admin_passkeys");
        }
    }
}
