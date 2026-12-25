using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Rename operational identity objects in place after the customer account cutover.
/// Retain row identifiers, tenant policies, privileges and existing FK enforcement.
/// </summary>
public partial class PreserveOperationalUserIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Rename(migrationBuilder, reverse: false);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Rename(migrationBuilder, reverse: true);

    private static void Rename(MigrationBuilder migrationBuilder, bool reverse)
    {
        const string schema = "identity";
        (string Original, string Current)[] tables =
        [
            ("admin_delegations", "user_delegations"),
            ("admin_passkeys", "user_passkeys"),
            ("admin_preferences", "user_preferences"),
            ("admin_roles", "user_roles"),
            ("admin_security_profiles", "user_security_profiles"),
            ("admin_user_groups", "user_group_memberships"),
            ("admin_workspace_entry_preferences", "user_workspace_entry_preferences"),
            ("admin_workspace_pins", "user_workspace_pins"),
            ("admins", "users"),
        ];

        foreach (var (original, current) in tables)
        {
            var source = reverse ? current : original;
            var target = reverse ? original : current;
            migrationBuilder.RenameTable(
                name: source,
                schema: schema,
                newName: target,
                newSchema: schema
            );
        }

        string DestinationTable(string original) =>
            reverse
                ? original
                : tables.FirstOrDefault(t => t.Original == original).Current ?? original;

        (string Table, string Original, string Current)[] columns =
        [
            ("admin_delegations", "delegate_admin_id", "delegate_user_id"),
            ("admin_delegations", "principal_admin_id", "principal_user_id"),
            ("admin_passkeys", "admin_id", "user_id"),
            ("admin_preferences", "admin_id", "user_id"),
            ("admin_roles", "admin_id", "user_id"),
            ("admin_security_profiles", "admin_id", "user_id"),
            (
                "admin_security_profiles",
                "succession_custodian_admin_id",
                "succession_custodian_user_id"
            ),
            ("admin_user_groups", "admin_id", "user_id"),
            ("admin_workspace_entry_preferences", "admin_id", "user_id"),
            ("admin_workspace_pins", "admin_id", "user_id"),
            ("device_registrations", "admin_id", "user_id"),
            ("external_logins", "admin_id", "user_id"),
            ("operational_scope_grants", "admin_id", "user_id"),
            ("operational_scope_grants", "granted_by_admin_id", "granted_by_user_id"),
            ("operational_scope_grants", "revoked_by_admin_id", "revoked_by_user_id"),
            ("otp_codes", "admin_id", "user_id"),
            ("password_reset_tokens", "initiated_by_admin_id", "initiated_by_user_id"),
            ("password_reset_tokens", "target_admin_id", "target_user_id"),
            ("personal_access_tokens", "admin_id", "user_id"),
            ("qr_login_sessions", "approved_by_admin_id", "approved_by_user_id"),
            ("refresh_tokens", "admin_id", "user_id"),
            ("refresh_tokens", "impersonator_admin_id", "impersonator_user_id"),
            ("scope_grants", "admin_id", "user_id"),
            ("scope_grants", "granted_by_admin_id", "granted_by_user_id"),
            ("scope_grants", "revoked_by_admin_id", "revoked_by_user_id"),
            ("settings_audit_logs", "changed_by_admin_id", "changed_by_user_id"),
            ("tenant_memberships", "admin_id", "user_id"),
            ("tenant_memberships", "granted_by_admin_id", "granted_by_user_id"),
            ("web_authn_challenges", "admin_id", "user_id"),
        ];

        foreach (var (table, original, current) in columns)
        {
            migrationBuilder.RenameColumn(
                name: reverse ? current : original,
                schema: schema,
                table: DestinationTable(table),
                newName: reverse ? original : current
            );
        }

        (string Table, string Original, string Current)[] indexes =
        [
            (
                "admin_delegations",
                "IX_admin_delegations_delegate_admin_id",
                "IX_user_delegations_delegate_user_id"
            ),
            (
                "admin_delegations",
                "IX_admin_delegations_principal_admin_id",
                "IX_user_delegations_principal_user_id"
            ),
            (
                "admin_delegations",
                "IX_admin_delegations_tenant_id",
                "IX_user_delegations_tenant_id"
            ),
            ("admin_passkeys", "IX_admin_passkeys_admin_id", "IX_user_passkeys_user_id"),
            ("admin_passkeys", "IX_admin_passkeys_credential_id", "IX_user_passkeys_credential_id"),
            ("admin_passkeys", "IX_admin_passkeys_tenant_id", "IX_user_passkeys_tenant_id"),
            ("admin_preferences", "IX_admin_preferences_admin_id", "IX_user_preferences_user_id"),
            (
                "admin_preferences",
                "IX_admin_preferences_tenant_id",
                "IX_user_preferences_tenant_id"
            ),
            ("admin_roles", "IX_admin_roles_admin_id", "IX_user_roles_user_id"),
            (
                "admin_roles",
                "IX_admin_roles_admin_id_role_id_tenant_id",
                "IX_user_roles_user_id_role_id_tenant_id"
            ),
            ("admin_roles", "IX_admin_roles_expires_at", "IX_user_roles_expires_at"),
            ("admin_roles", "IX_admin_roles_is_deleted", "IX_user_roles_is_deleted"),
            ("admin_roles", "IX_admin_roles_role_id", "IX_user_roles_role_id"),
            ("admin_roles", "IX_admin_roles_tenant_id", "IX_user_roles_tenant_id"),
            (
                "admin_security_profiles",
                "IX_admin_security_profiles_admin_id",
                "IX_user_security_profiles_user_id"
            ),
            (
                "admin_security_profiles",
                "IX_admin_security_profiles_tenant_id",
                "IX_user_security_profiles_tenant_id"
            ),
            (
                "admin_user_groups",
                "IX_admin_user_groups_admin_id",
                "IX_user_group_memberships_user_id"
            ),
            (
                "admin_user_groups",
                "IX_admin_user_groups_admin_id_user_group_id",
                "IX_user_group_memberships_user_id_user_group_id"
            ),
            (
                "admin_user_groups",
                "IX_admin_user_groups_is_deleted",
                "IX_user_group_memberships_is_deleted"
            ),
            (
                "admin_user_groups",
                "IX_admin_user_groups_user_group_id",
                "IX_user_group_memberships_user_group_id"
            ),
            (
                "admin_workspace_entry_preferences",
                "IX_ADM_WS_ENTRY_ADM_CTX",
                "IX_USR_WS_ENTRY_USR_CTX"
            ),
            ("admin_workspace_entry_preferences", "IX_ADM_WS_ENTRY_DEL", "IX_USR_WS_ENTRY_DEL"),
            ("admin_workspace_entry_preferences", "IX_ADM_WS_ENTRY_MENU", "IX_USR_WS_ENTRY_MENU"),
            ("admin_workspace_entry_preferences", "IX_ADM_WS_ENTRY_WS", "IX_USR_WS_ENTRY_WS"),
            (
                "admin_workspace_entry_preferences",
                "UX_ADMIN_WS_ENTRY_PREF",
                "UX_USER_WS_ENTRY_PREF"
            ),
            (
                "admin_workspace_pins",
                "IX_admin_workspace_pins_admin_id_tenant_id",
                "IX_user_workspace_pins_user_id_tenant_id"
            ),
            (
                "admin_workspace_pins",
                "IX_admin_workspace_pins_admin_id_tenant_id_workspace_id",
                "IX_user_workspace_pins_user_id_tenant_id_workspace_id"
            ),
            (
                "admin_workspace_pins",
                "IX_admin_workspace_pins_workspace_id",
                "IX_user_workspace_pins_workspace_id"
            ),
            ("admins", "IX_admins_account_setup_token_hash", "IX_users_account_setup_token_hash"),
            ("admins", "IX_admins_email", "IX_users_email"),
            ("admins", "IX_admins_is_active", "IX_users_is_active"),
            ("admins", "IX_admins_is_deleted", "IX_users_is_deleted"),
            ("admins", "IX_admins_magic_link_token_hash", "IX_users_magic_link_token_hash"),
            ("admins", "IX_admins_password_reset_token_hash", "IX_users_password_reset_token_hash"),
            ("admins", "IX_admins_tenant_id", "IX_users_tenant_id"),
            ("admins", "IX_admins_tenant_id_email", "IX_users_tenant_id_email"),
            (
                "admins",
                "IX_admins_tenant_id_is_active_is_deleted",
                "IX_users_tenant_id_is_active_is_deleted"
            ),
            ("admins", "IX_admins_username", "IX_users_username"),
            (
                "device_registrations",
                "IX_device_registrations_admin_id",
                "IX_device_registrations_user_id"
            ),
            ("external_logins", "IX_external_logins_admin_id", "IX_external_logins_user_id"),
            (
                "operational_scope_grants",
                "IX_operational_scope_grants_admin_id_tenant_id_target_kind_tar~",
                "IX_operational_scope_grants_user_id_tenant_id_target_kind_targ~"
            ),
            ("otp_codes", "IX_otp_codes_admin_id", "IX_otp_codes_user_id"),
            ("password_reset_tokens", "IX_PwdResetTok_TargetAdmin", "IX_PwdResetTok_TargetUser"),
            (
                "personal_access_tokens",
                "IX_personal_access_tokens_admin_id",
                "IX_personal_access_tokens_user_id"
            ),
            (
                "qr_login_sessions",
                "IX_qr_login_sessions_approved_by_admin_id",
                "IX_qr_login_sessions_approved_by_user_id"
            ),
            ("refresh_tokens", "IX_refresh_tokens_admin_id", "IX_refresh_tokens_user_id"),
            ("scope_grants", "IX_scope_grants_admin_id", "IX_scope_grants_user_id"),
            (
                "scope_grants",
                "IX_scope_grants_admin_id_permission_id_is_revoked",
                "IX_scope_grants_user_id_permission_id_is_revoked"
            ),
            (
                "settings_audit_logs",
                "IX_settings_audit_logs_changed_by_admin_id",
                "IX_settings_audit_logs_changed_by_user_id"
            ),
            (
                "tenant_memberships",
                "IX_tenant_memberships_admin_id",
                "IX_tenant_memberships_user_id"
            ),
            (
                "tenant_memberships",
                "IX_tenant_memberships_admin_id_member_tenant_id",
                "IX_tenant_memberships_user_id_member_tenant_id"
            ),
            (
                "web_authn_challenges",
                "IX_web_authn_challenges_admin_id_ceremony_type",
                "IX_web_authn_challenges_user_id_ceremony_type"
            ),
        ];

        foreach (var (table, original, current) in indexes)
        {
            migrationBuilder.RenameIndex(
                name: reverse ? current : original,
                schema: schema,
                table: DestinationTable(table),
                newName: reverse ? original : current
            );
        }

        (string Table, string Original, string Current)[] constraints =
        [
            ("admin_delegations", "PK_admin_delegations", "PK_user_delegations"),
            (
                "admin_delegations",
                "FK_admin_delegations_admins_principal_admin_id",
                "FK_user_delegations_users_principal_user_id"
            ),
            ("admin_passkeys", "PK_admin_passkeys", "PK_user_passkeys"),
            (
                "admin_passkeys",
                "FK_admin_passkeys_admins_admin_id",
                "FK_user_passkeys_users_user_id"
            ),
            ("admin_preferences", "PK_admin_preferences", "PK_user_preferences"),
            (
                "admin_preferences",
                "FK_admin_preferences_admins_admin_id",
                "FK_user_preferences_users_user_id"
            ),
            ("admin_roles", "PK_admin_roles", "PK_user_roles"),
            ("admin_roles", "FK_admin_roles_admins_admin_id", "FK_user_roles_users_user_id"),
            ("admin_roles", "FK_admin_roles_roles_role_id", "FK_user_roles_roles_role_id"),
            ("admin_roles", "FK_admin_roles_tenants_tenant_id", "FK_user_roles_tenants_tenant_id"),
            ("admin_security_profiles", "PK_admin_security_profiles", "PK_user_security_profiles"),
            (
                "admin_security_profiles",
                "FK_admin_security_profiles_admins_admin_id",
                "FK_user_security_profiles_users_user_id"
            ),
            ("admin_user_groups", "PK_admin_user_groups", "PK_user_group_memberships"),
            (
                "admin_user_groups",
                "FK_admin_user_groups_admins_admin_id",
                "FK_user_group_memberships_users_user_id"
            ),
            (
                "admin_user_groups",
                "FK_admin_user_groups_user_groups_user_group_id",
                "FK_user_group_memberships_user_groups_user_group_id"
            ),
            (
                "admin_workspace_entry_preferences",
                "PK_admin_workspace_entry_preferences",
                "PK_user_workspace_entry_preferences"
            ),
            (
                "admin_workspace_entry_preferences",
                "FK_admin_workspace_entry_preferences_admins_admin_id",
                "FK_user_workspace_entry_preferences_users_user_id"
            ),
            (
                "admin_workspace_entry_preferences",
                "FK_admin_workspace_entry_preferences_menu_items_menu_item_id",
                "FK_user_workspace_entry_preferences_menu_items_menu_item_id"
            ),
            (
                "admin_workspace_entry_preferences",
                "FK_admin_workspace_entry_preferences_workspaces_workspace_id",
                "FK_user_workspace_entry_preferences_workspaces_workspace_id"
            ),
            ("admin_workspace_pins", "PK_admin_workspace_pins", "PK_user_workspace_pins"),
            (
                "admin_workspace_pins",
                "FK_admin_workspace_pins_admins_admin_id",
                "FK_user_workspace_pins_users_user_id"
            ),
            (
                "admin_workspace_pins",
                "FK_admin_workspace_pins_workspaces_workspace_id",
                "FK_user_workspace_pins_workspaces_workspace_id"
            ),
            ("admins", "PK_admins", "PK_users"),
            ("admins", "FK_admins_tenants_tenant_id", "FK_users_tenants_tenant_id"),
            (
                "device_registrations",
                "FK_device_registrations_admins_admin_id",
                "FK_device_registrations_users_user_id"
            ),
            (
                "external_logins",
                "FK_external_logins_admins_admin_id",
                "FK_external_logins_users_user_id"
            ),
            (
                "operational_scope_grants",
                "FK_operational_scope_grants_admins_admin_id",
                "FK_operational_scope_grants_users_user_id"
            ),
            ("otp_codes", "FK_otp_codes_admins_admin_id", "FK_otp_codes_users_user_id"),
            (
                "personal_access_tokens",
                "FK_personal_access_tokens_admins_admin_id",
                "FK_personal_access_tokens_users_user_id"
            ),
            (
                "qr_login_sessions",
                "FK_qr_login_sessions_admins_approved_by_admin_id",
                "FK_qr_login_sessions_users_approved_by_user_id"
            ),
            (
                "refresh_tokens",
                "FK_refresh_tokens_admins_admin_id",
                "FK_refresh_tokens_users_user_id"
            ),
            ("scope_grants", "FK_scope_grants_admins_admin_id", "FK_scope_grants_users_user_id"),
            (
                "settings_audit_logs",
                "FK_settings_audit_logs_admins_changed_by_admin_id",
                "FK_settings_audit_logs_users_changed_by_user_id"
            ),
            (
                "tenant_memberships",
                "FK_tenant_memberships_admins_admin_id",
                "FK_tenant_memberships_users_user_id"
            ),
            (
                "web_authn_challenges",
                "FK_web_authn_challenges_admins_admin_id",
                "FK_web_authn_challenges_users_user_id"
            ),
        ];

        foreach (var (table, original, current) in constraints)
        {
            // EF has no RenameConstraint operation. Only fixed identifiers above are used.
            var source = reverse ? current : original;
            var target = reverse ? original : current;
            migrationBuilder.Sql(
                $"ALTER TABLE \"{schema}\".\"{DestinationTable(table)}\" RENAME CONSTRAINT \"{source}\" TO \"{target}\";"
            );
        }

        if (!reverse)
        {
            // VETO-5 (#80) & #85 item 5: Lock refresh_tokens, verify complete RLS visibility, and
            // non-destructively revoke active pre-cutover operational refresh tokens so fresh sign-in
            // is required on the P02 principal contract. CustomerAccount rows stay untouched.
            migrationBuilder.Sql(
                $"""
                LOCK TABLE {schema}.refresh_tokens IN SHARE ROW EXCLUSIVE MODE;
                DO $revoke_operational_rt$
                BEGIN
                    IF row_security_active('{schema}.refresh_tokens') THEN
                        RAISE EXCEPTION 'Operational refresh token cutover revocation requires complete row visibility';
                    END IF;
                    UPDATE "{schema}"."refresh_tokens"
                    SET "revoked_at" = CURRENT_TIMESTAMP,
                        "revoked_reason" = 'P02 principal cutover - fresh sign-in required'
                    WHERE ("user_id" IS NOT NULL OR "impersonator_user_id" IS NOT NULL)
                      AND "revoked_at" IS NULL;
                END;
                $revoke_operational_rt$;
                """
            );
        }
    }
}
