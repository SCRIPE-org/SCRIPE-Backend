using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle;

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
        const string schema = "IDENTITY";
        (string Original, string Current)[] tables =
        [
            ("ADMIN_DELEGATIONS", "USER_DELEGATIONS"),
            ("ADMIN_PASSKEYS", "USER_PASSKEYS"),
            ("ADMIN_PREFERENCES", "USER_PREFERENCES"),
            ("ADMIN_ROLES", "USER_ROLES"),
            ("ADMIN_SECURITY_PROFILES", "USER_SECURITY_PROFILES"),
            ("ADMIN_USER_GROUPS", "USER_GROUP_MEMBERSHIPS"),
            ("ADMIN_WORKSPACE_ENTRY_PREFERENCES", "USER_WORKSPACE_ENTRY_PREFERENCES"),
            ("ADMIN_WORKSPACE_PINS", "USER_WORKSPACE_PINS"),
            ("ADMINS", "USERS"),
        ];

        // Fail closed if ANY VPD policy (enabled OR disabled) remains on renamed/altered Identity tables
        // or child tables joining ADMINS (NOTIFICATION_PREFERENCES, PASSWORD_HISTORIES).
        // Oracle carries RLS_P*_<old_hash8> across ALTER TABLE ... RENAME TO regardless of ENABLE state,
        // causing ORA-28113; no EXEMPT ACCESS POLICY bypass is allowed here.
        migrationBuilder.Sql(
            $"""
            DECLARE
                v_policies NUMBER;
            BEGIN
                SELECT COUNT(*) INTO v_policies
                FROM ALL_POLICIES
                WHERE OBJECT_OWNER = '{schema}'
                  AND POLICY_NAME LIKE 'RLS\_P%' ESCAPE '\'
                  AND OBJECT_NAME IN (
                      'ADMIN_DELEGATIONS','USER_DELEGATIONS',
                      'ADMIN_PASSKEYS','USER_PASSKEYS',
                      'ADMIN_PREFERENCES','USER_PREFERENCES',
                      'ADMIN_ROLES','USER_ROLES',
                      'ADMIN_SECURITY_PROFILES','USER_SECURITY_PROFILES',
                      'ADMIN_USER_GROUPS','USER_GROUP_MEMBERSHIPS',
                      'ADMIN_WORKSPACE_ENTRY_PREFERENCES','USER_WORKSPACE_ENTRY_PREFERENCES',
                      'ADMIN_WORKSPACE_PINS','USER_WORKSPACE_PINS',
                      'ADMINS','USERS',
                      'DEVICE_REGISTRATIONS','EXTERNAL_LOGINS',
                      'NOTIFICATION_PREFERENCES','OPERATIONAL_SCOPE_GRANTS',
                      'OTP_CODES','PASSWORD_HISTORIES','PASSWORD_RESET_TOKENS',
                      'PERSONAL_ACCESS_TOKENS','QR_LOGIN_SESSIONS','REFRESH_TOKENS',
                      'SCOPE_GRANTS','SETTINGS_AUDIT_LOGS','TENANT_MEMBERSHIPS',
                      'WEB_AUTHN_CHALLENGES'
                  );
                IF v_policies > 0 THEN
                    RAISE_APPLICATION_ERROR(-20115, 'Remove all Identity VPD policies (including disabled policies) via scripe db rls apply -m Identity --mode off before running PreserveOperationalUserIdentity, then re-apply --mode enforce.');
                END IF;
            END;
            """
        );

        foreach (var (original, current) in tables)
        {
            var source = reverse ? current : original;
            var target = reverse ? original : current;
            // Oracle's native table rename must explicitly qualify the source schema.
            migrationBuilder.Sql($"ALTER TABLE \"{schema}\".\"{source}\" RENAME TO \"{target}\"");
        }

        string DestinationTable(string original) =>
            reverse
                ? original
                : tables.FirstOrDefault(t => t.Original == original).Current ?? original;

        (string Table, string Original, string Current)[] columns =
        [
            ("ADMIN_DELEGATIONS", "DELEGATE_ADMIN_ID", "DELEGATE_USER_ID"),
            ("ADMIN_DELEGATIONS", "PRINCIPAL_ADMIN_ID", "PRINCIPAL_USER_ID"),
            ("ADMIN_PASSKEYS", "ADMIN_ID", "USER_ID"),
            ("ADMIN_PREFERENCES", "ADMIN_ID", "USER_ID"),
            ("ADMIN_ROLES", "ADMIN_ID", "USER_ID"),
            ("ADMIN_SECURITY_PROFILES", "ADMIN_ID", "USER_ID"),
            (
                "ADMIN_SECURITY_PROFILES",
                "SUCCESSION_CUSTODIAN_ADMIN_ID",
                "SUCCESSION_CUSTODIAN_USER_ID"
            ),
            ("ADMIN_USER_GROUPS", "ADMIN_ID", "USER_ID"),
            ("ADMIN_WORKSPACE_ENTRY_PREFERENCES", "ADMIN_ID", "USER_ID"),
            ("ADMIN_WORKSPACE_PINS", "ADMIN_ID", "USER_ID"),
            ("DEVICE_REGISTRATIONS", "ADMIN_ID", "USER_ID"),
            ("EXTERNAL_LOGINS", "ADMIN_ID", "USER_ID"),
            ("OPERATIONAL_SCOPE_GRANTS", "ADMIN_ID", "USER_ID"),
            ("OPERATIONAL_SCOPE_GRANTS", "GRANTED_BY_ADMIN_ID", "GRANTED_BY_USER_ID"),
            ("OPERATIONAL_SCOPE_GRANTS", "REVOKED_BY_ADMIN_ID", "REVOKED_BY_USER_ID"),
            ("OTP_CODES", "ADMIN_ID", "USER_ID"),
            ("PASSWORD_RESET_TOKENS", "INITIATED_BY_ADMIN_ID", "INITIATED_BY_USER_ID"),
            ("PASSWORD_RESET_TOKENS", "TARGET_ADMIN_ID", "TARGET_USER_ID"),
            ("PERSONAL_ACCESS_TOKENS", "ADMIN_ID", "USER_ID"),
            ("QR_LOGIN_SESSIONS", "APPROVED_BY_ADMIN_ID", "APPROVED_BY_USER_ID"),
            ("REFRESH_TOKENS", "ADMIN_ID", "USER_ID"),
            ("REFRESH_TOKENS", "IMPERSONATOR_ADMIN_ID", "IMPERSONATOR_USER_ID"),
            ("SCOPE_GRANTS", "ADMIN_ID", "USER_ID"),
            ("SCOPE_GRANTS", "GRANTED_BY_ADMIN_ID", "GRANTED_BY_USER_ID"),
            ("SCOPE_GRANTS", "REVOKED_BY_ADMIN_ID", "REVOKED_BY_USER_ID"),
            ("SETTINGS_AUDIT_LOGS", "CHANGED_BY_ADMIN_ID", "CHANGED_BY_USER_ID"),
            ("TENANT_MEMBERSHIPS", "ADMIN_ID", "USER_ID"),
            ("TENANT_MEMBERSHIPS", "GRANTED_BY_ADMIN_ID", "GRANTED_BY_USER_ID"),
            ("WEB_AUTHN_CHALLENGES", "ADMIN_ID", "USER_ID"),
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
                "ADMIN_DELEGATIONS",
                "IX_ADMIN_DELEGATIONS_DELEGATE_ADMIN_ID",
                "IX_USER_DELEGATIONS_DELEGATE_USER_ID"
            ),
            (
                "ADMIN_DELEGATIONS",
                "IX_ADMIN_DELEGATIONS_PRINCIPAL_ADMIN_ID",
                "IX_USER_DELEGATIONS_PRINCIPAL_USER_ID"
            ),
            (
                "ADMIN_DELEGATIONS",
                "IX_ADMIN_DELEGATIONS_TENANT_ID",
                "IX_USER_DELEGATIONS_TENANT_ID"
            ),
            ("ADMIN_PASSKEYS", "IX_ADMIN_PASSKEYS_ADMIN_ID", "IX_USER_PASSKEYS_USER_ID"),
            ("ADMIN_PASSKEYS", "IX_ADMIN_PASSKEYS_CREDENTIAL_ID", "IX_USER_PASSKEYS_CREDENTIAL_ID"),
            ("ADMIN_PASSKEYS", "IX_admin_passkeys_tenant_id", "IX_user_passkeys_tenant_id"),
            ("ADMIN_PREFERENCES", "IX_ADMIN_PREFERENCES_ADMIN_ID", "IX_USER_PREFERENCES_USER_ID"),
            (
                "ADMIN_PREFERENCES",
                "IX_ADMIN_PREFERENCES_TENANT_ID",
                "IX_USER_PREFERENCES_TENANT_ID"
            ),
            ("ADMIN_ROLES", "IX_ADMIN_ROLES_ADMIN_ID", "IX_USER_ROLES_USER_ID"),
            (
                "ADMIN_ROLES",
                "IX_ADMIN_ROLES_ADMIN_ID_ROLE_ID_TENANT_ID",
                "IX_USER_ROLES_USER_ID_ROLE_ID_TENANT_ID"
            ),
            ("ADMIN_ROLES", "IX_ADMIN_ROLES_EXPIRES_AT", "IX_USER_ROLES_EXPIRES_AT"),
            ("ADMIN_ROLES", "IX_ADMIN_ROLES_IS_DELETED", "IX_USER_ROLES_IS_DELETED"),
            ("ADMIN_ROLES", "IX_ADMIN_ROLES_ROLE_ID", "IX_USER_ROLES_ROLE_ID"),
            ("ADMIN_ROLES", "IX_ADMIN_ROLES_TENANT_ID", "IX_USER_ROLES_TENANT_ID"),
            (
                "ADMIN_SECURITY_PROFILES",
                "IX_ADMIN_SECURITY_PROFILES_ADMIN_ID",
                "IX_USER_SECURITY_PROFILES_USER_ID"
            ),
            (
                "ADMIN_SECURITY_PROFILES",
                "IX_ADMIN_SECURITY_PROFILES_TENANT_ID",
                "IX_USER_SECURITY_PROFILES_TENANT_ID"
            ),
            (
                "ADMIN_USER_GROUPS",
                "IX_ADMIN_USER_GROUPS_ADMIN_ID",
                "IX_USER_GROUP_MEMBERSHIPS_USER_ID"
            ),
            (
                "ADMIN_USER_GROUPS",
                "IX_ADMIN_USER_GROUPS_ADMIN_ID_USER_GROUP_ID",
                "IX_USER_GROUP_MEMBERSHIPS_USER_ID_USER_GROUP_ID"
            ),
            (
                "ADMIN_USER_GROUPS",
                "IX_ADMIN_USER_GROUPS_IS_DELETED",
                "IX_USER_GROUP_MEMBERSHIPS_IS_DELETED"
            ),
            (
                "ADMIN_USER_GROUPS",
                "IX_ADMIN_USER_GROUPS_USER_GROUP_ID",
                "IX_USER_GROUP_MEMBERSHIPS_USER_GROUP_ID"
            ),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "IX_ADM_WS_ENTRY_ADM_CTX",
                "IX_USR_WS_ENTRY_USR_CTX"
            ),
            ("ADMIN_WORKSPACE_ENTRY_PREFERENCES", "IX_ADM_WS_ENTRY_DEL", "IX_USR_WS_ENTRY_DEL"),
            ("ADMIN_WORKSPACE_ENTRY_PREFERENCES", "IX_ADM_WS_ENTRY_MENU", "IX_USR_WS_ENTRY_MENU"),
            ("ADMIN_WORKSPACE_ENTRY_PREFERENCES", "IX_ADM_WS_ENTRY_WS", "IX_USR_WS_ENTRY_WS"),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "UX_ADMIN_WS_ENTRY_PREF",
                "UX_USER_WS_ENTRY_PREF"
            ),
            (
                "ADMIN_WORKSPACE_PINS",
                "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID",
                "IX_USER_WORKSPACE_PINS_USER_ID_TENANT_ID"
            ),
            (
                "ADMIN_WORKSPACE_PINS",
                "IX_ADMIN_WORKSPACE_PINS_ADMIN_ID_TENANT_ID_WORKSPACE_ID",
                "IX_USER_WORKSPACE_PINS_USER_ID_TENANT_ID_WORKSPACE_ID"
            ),
            (
                "ADMIN_WORKSPACE_PINS",
                "IX_ADMIN_WORKSPACE_PINS_WORKSPACE_ID",
                "IX_USER_WORKSPACE_PINS_WORKSPACE_ID"
            ),
            ("ADMINS", "IX_ADMINS_ACCOUNT_SETUP_TOKEN_HASH", "IX_USERS_ACCOUNT_SETUP_TOKEN_HASH"),
            ("ADMINS", "IX_ADMINS_EMAIL", "IX_USERS_EMAIL"),
            ("ADMINS", "IX_ADMINS_IS_ACTIVE", "IX_USERS_IS_ACTIVE"),
            ("ADMINS", "IX_ADMINS_IS_DELETED", "IX_USERS_IS_DELETED"),
            ("ADMINS", "IX_ADMINS_MAGIC_LINK_TOKEN_HASH", "IX_USERS_MAGIC_LINK_TOKEN_HASH"),
            ("ADMINS", "IX_ADMINS_PASSWORD_RESET_TOKEN_HASH", "IX_USERS_PASSWORD_RESET_TOKEN_HASH"),
            ("ADMINS", "IX_ADMINS_TENANT_ID", "IX_USERS_TENANT_ID"),
            ("ADMINS", "IX_ADMINS_TENANT_ID_EMAIL", "IX_USERS_TENANT_ID_EMAIL"),
            (
                "ADMINS",
                "IX_ADMINS_TENANT_ID_IS_ACTIVE_IS_DELETED",
                "IX_USERS_TENANT_ID_IS_ACTIVE_IS_DELETED"
            ),
            ("ADMINS", "IX_ADMINS_USERNAME", "IX_USERS_USERNAME"),
            (
                "DEVICE_REGISTRATIONS",
                "IX_DEVICE_REGISTRATIONS_ADMIN_ID",
                "IX_DEVICE_REGISTRATIONS_USER_ID"
            ),
            ("EXTERNAL_LOGINS", "IX_EXTERNAL_LOGINS_ADMIN_ID", "IX_EXTERNAL_LOGINS_USER_ID"),
            (
                "OPERATIONAL_SCOPE_GRANTS",
                "IX_OPERATIONAL_SCOPE_GRANTS_ADMIN_ID_TENANT_ID_TARGET_KIND_TARGET_ID_IS_REVOKED",
                "IX_OPERATIONAL_SCOPE_GRANTS_USER_ID_TENANT_ID_TARGET_KIND_TARGET_ID_IS_REVOKED"
            ),
            ("OTP_CODES", "IX_OTP_CODES_ADMIN_ID", "IX_OTP_CODES_USER_ID"),
            ("PASSWORD_RESET_TOKENS", "IX_PwdResetTok_TargetAdmin", "IX_PwdResetTok_TargetUser"),
            (
                "PERSONAL_ACCESS_TOKENS",
                "IX_PERSONAL_ACCESS_TOKENS_ADMIN_ID",
                "IX_PERSONAL_ACCESS_TOKENS_USER_ID"
            ),
            (
                "QR_LOGIN_SESSIONS",
                "IX_QR_LOGIN_SESSIONS_APPROVED_BY_ADMIN_ID",
                "IX_QR_LOGIN_SESSIONS_APPROVED_BY_USER_ID"
            ),
            ("REFRESH_TOKENS", "IX_REFRESH_TOKENS_ADMIN_ID", "IX_REFRESH_TOKENS_USER_ID"),
            ("SCOPE_GRANTS", "IX_SCOPE_GRANTS_ADMIN_ID", "IX_SCOPE_GRANTS_USER_ID"),
            (
                "SCOPE_GRANTS",
                "IX_SCOPE_GRANTS_ADMIN_ID_PERMISSION_ID_IS_REVOKED",
                "IX_SCOPE_GRANTS_USER_ID_PERMISSION_ID_IS_REVOKED"
            ),
            (
                "SETTINGS_AUDIT_LOGS",
                "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_ADMIN_ID",
                "IX_SETTINGS_AUDIT_LOGS_CHANGED_BY_USER_ID"
            ),
            (
                "TENANT_MEMBERSHIPS",
                "IX_TENANT_MEMBERSHIPS_ADMIN_ID",
                "IX_TENANT_MEMBERSHIPS_USER_ID"
            ),
            (
                "TENANT_MEMBERSHIPS",
                "IX_TENANT_MEMBERSHIPS_ADMIN_ID_MEMBER_TENANT_ID",
                "IX_TENANT_MEMBERSHIPS_USER_ID_MEMBER_TENANT_ID"
            ),
            (
                "WEB_AUTHN_CHALLENGES",
                "IX_WEB_AUTHN_CHALLENGES_ADMIN_ID_CEREMONY_TYPE",
                "IX_WEB_AUTHN_CHALLENGES_USER_ID_CEREMONY_TYPE"
            ),
            (
                "ADMIN_PASSKEYS",
                "IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID",
                "IX_USER_PASSKEYS_ACTIVE_CREDENTIAL_ID"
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
            ("ADMIN_DELEGATIONS", "PK_ADMIN_DELEGATIONS", "PK_USER_DELEGATIONS"),
            (
                "ADMIN_DELEGATIONS",
                "FK_ADMIN_DELEGATIONS_ADMINS_PRINCIPAL_ADMIN_ID",
                "FK_USER_DELEGATIONS_USERS_PRINCIPAL_USER_ID"
            ),
            ("ADMIN_PASSKEYS", "PK_ADMIN_PASSKEYS", "PK_USER_PASSKEYS"),
            (
                "ADMIN_PASSKEYS",
                "FK_ADMIN_PASSKEYS_ADMINS_ADMIN_ID",
                "FK_USER_PASSKEYS_USERS_USER_ID"
            ),
            ("ADMIN_PREFERENCES", "PK_ADMIN_PREFERENCES", "PK_USER_PREFERENCES"),
            (
                "ADMIN_PREFERENCES",
                "FK_ADMIN_PREFERENCES_ADMINS_ADMIN_ID",
                "FK_USER_PREFERENCES_USERS_USER_ID"
            ),
            ("ADMIN_ROLES", "PK_ADMIN_ROLES", "PK_USER_ROLES"),
            ("ADMIN_ROLES", "FK_ADMIN_ROLES_ADMINS_ADMIN_ID", "FK_USER_ROLES_USERS_USER_ID"),
            ("ADMIN_ROLES", "FK_ADMIN_ROLES_ROLES_ROLE_ID", "FK_USER_ROLES_ROLES_ROLE_ID"),
            ("ADMIN_ROLES", "FK_ADMIN_ROLES_TENANTS_TENANT_ID", "FK_USER_ROLES_TENANTS_TENANT_ID"),
            ("ADMIN_SECURITY_PROFILES", "PK_ADMIN_SECURITY_PROFILES", "PK_USER_SECURITY_PROFILES"),
            (
                "ADMIN_SECURITY_PROFILES",
                "FK_ADMIN_SECURITY_PROFILES_ADMINS_ADMIN_ID",
                "FK_USER_SECURITY_PROFILES_USERS_USER_ID"
            ),
            ("ADMIN_USER_GROUPS", "PK_ADMIN_USER_GROUPS", "PK_USER_GROUP_MEMBERSHIPS"),
            (
                "ADMIN_USER_GROUPS",
                "FK_ADMIN_USER_GROUPS_ADMINS_ADMIN_ID",
                "FK_USER_GROUP_MEMBERSHIPS_USERS_USER_ID"
            ),
            (
                "ADMIN_USER_GROUPS",
                "FK_ADMIN_USER_GROUPS_USER_GROUPS_USER_GROUP_ID",
                "FK_USER_GROUP_MEMBERSHIPS_USER_GROUPS_USER_GROUP_ID"
            ),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "PK_ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "PK_USER_WORKSPACE_ENTRY_PREFERENCES"
            ),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_ADMINS_ADMIN_ID",
                "FK_USER_WORKSPACE_ENTRY_PREFERENCES_USERS_USER_ID"
            ),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_MENU_ITEMS_MENU_ITEM_ID",
                "FK_USER_WORKSPACE_ENTRY_PREFERENCES_MENU_ITEMS_MENU_ITEM_ID"
            ),
            (
                "ADMIN_WORKSPACE_ENTRY_PREFERENCES",
                "FK_ADMIN_WORKSPACE_ENTRY_PREFERENCES_WORKSPACES_WORKSPACE_ID",
                "FK_USER_WORKSPACE_ENTRY_PREFERENCES_WORKSPACES_WORKSPACE_ID"
            ),
            ("ADMIN_WORKSPACE_PINS", "PK_ADMIN_WORKSPACE_PINS", "PK_USER_WORKSPACE_PINS"),
            (
                "ADMIN_WORKSPACE_PINS",
                "FK_ADMIN_WORKSPACE_PINS_ADMINS_ADMIN_ID",
                "FK_USER_WORKSPACE_PINS_USERS_USER_ID"
            ),
            (
                "ADMIN_WORKSPACE_PINS",
                "FK_ADMIN_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID",
                "FK_USER_WORKSPACE_PINS_WORKSPACES_WORKSPACE_ID"
            ),
            ("ADMINS", "PK_ADMINS", "PK_USERS"),
            ("ADMINS", "FK_ADMINS_TENANTS_TENANT_ID", "FK_USERS_TENANTS_TENANT_ID"),
            (
                "DEVICE_REGISTRATIONS",
                "FK_DEVICE_REGISTRATIONS_ADMINS_ADMIN_ID",
                "FK_DEVICE_REGISTRATIONS_USERS_USER_ID"
            ),
            (
                "EXTERNAL_LOGINS",
                "FK_EXTERNAL_LOGINS_ADMINS_ADMIN_ID",
                "FK_EXTERNAL_LOGINS_USERS_USER_ID"
            ),
            (
                "OPERATIONAL_SCOPE_GRANTS",
                "FK_OPERATIONAL_SCOPE_GRANTS_ADMINS_ADMIN_ID",
                "FK_OPERATIONAL_SCOPE_GRANTS_USERS_USER_ID"
            ),
            ("OTP_CODES", "FK_OTP_CODES_ADMINS_ADMIN_ID", "FK_OTP_CODES_USERS_USER_ID"),
            (
                "PERSONAL_ACCESS_TOKENS",
                "FK_PERSONAL_ACCESS_TOKENS_ADMINS_ADMIN_ID",
                "FK_PERSONAL_ACCESS_TOKENS_USERS_USER_ID"
            ),
            (
                "QR_LOGIN_SESSIONS",
                "FK_QR_LOGIN_SESSIONS_ADMINS_APPROVED_BY_ADMIN_ID",
                "FK_QR_LOGIN_SESSIONS_USERS_APPROVED_BY_USER_ID"
            ),
            (
                "REFRESH_TOKENS",
                "FK_REFRESH_TOKENS_ADMINS_ADMIN_ID",
                "FK_REFRESH_TOKENS_USERS_USER_ID"
            ),
            ("SCOPE_GRANTS", "FK_SCOPE_GRANTS_ADMINS_ADMIN_ID", "FK_SCOPE_GRANTS_USERS_USER_ID"),
            (
                "SETTINGS_AUDIT_LOGS",
                "FK_SETTINGS_AUDIT_LOGS_ADMINS_CHANGED_BY_ADMIN_ID",
                "FK_SETTINGS_AUDIT_LOGS_USERS_CHANGED_BY_USER_ID"
            ),
            (
                "TENANT_MEMBERSHIPS",
                "FK_TENANT_MEMBERSHIPS_ADMINS_ADMIN_ID",
                "FK_TENANT_MEMBERSHIPS_USERS_USER_ID"
            ),
            (
                "WEB_AUTHN_CHALLENGES",
                "FK_WEB_AUTHN_CHALLENGES_ADMINS_ADMIN_ID",
                "FK_WEB_AUTHN_CHALLENGES_USERS_USER_ID"
            ),
        ];

        foreach (var (table, original, current) in constraints)
        {
            // EF has no RenameConstraint operation. Only fixed identifiers above are used.
            var source = reverse ? current : original;
            var target = reverse ? original : current;
            migrationBuilder.Sql(
                $"ALTER TABLE \"{schema}\".\"{DestinationTable(table)}\" RENAME CONSTRAINT \"{source}\" TO \"{target}\""
            );
            // Oracle RENAME CONSTRAINT does not rename the backing unique index for primary keys.
            if (source.StartsWith("PK_", StringComparison.Ordinal))
            {
                migrationBuilder.Sql(
                    $"ALTER INDEX \"{schema}\".\"{source}\" RENAME TO \"{target}\""
                );
            }
        }

        if (!reverse)
        {
            // VETO-5 (#80): Non-destructively revoke active pre-cutover operational refresh tokens
            // so fresh sign-in is required on the P02 principal contract. CustomerAccount rows stay untouched.
            migrationBuilder.Sql(
                $"""
                UPDATE "{schema}"."REFRESH_TOKENS"
                SET "REVOKED_AT" = SYS_EXTRACT_UTC(SYSTIMESTAMP),
                    "REVOKED_REASON" = 'P02 principal cutover - fresh sign-in required'
                WHERE ("USER_ID" IS NOT NULL OR "IMPERSONATOR_USER_ID" IS NOT NULL)
                  AND "REVOKED_AT" IS NULL
                """
            );
        }
    }
}
