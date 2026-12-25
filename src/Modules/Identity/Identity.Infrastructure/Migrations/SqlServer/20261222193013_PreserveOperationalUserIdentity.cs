using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer;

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
            ("AdminDelegations", "UserDelegations"),
            ("AdminPasskeys", "UserPasskeys"),
            ("AdminPreferences", "UserPreferences"),
            ("AdminRoles", "UserRoles"),
            ("Admins", "Users"),
            ("AdminSecurityProfiles", "UserSecurityProfiles"),
            ("AdminUserGroups", "UserGroupMemberships"),
            ("AdminWorkspaceEntryPreferences", "UserWorkspaceEntryPreferences"),
            ("AdminWorkspacePins", "UserWorkspacePins"),
        ];

        // Fail closed before renaming when any enabled or SCHEMABINDING security policy (incl. STATE = OFF)
        // or SCHEMABINDING [rls] TVF still binds the [identity] schema (prevents Error 15336 and orphaned TVFs).
        migrationBuilder.Sql(
            $"""
            IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                THROW 51110, 'Operational user identity migration requires VIEW DEFINITION metadata visibility.', 1;
            IF EXISTS (
                SELECT 1
                FROM sys.security_predicates AS p
                INNER JOIN sys.security_policies AS s ON s.object_id = p.object_id
                WHERE (s.is_enabled = 1 OR s.is_schema_bound = 1)
                  AND OBJECT_SCHEMA_NAME(p.target_object_id) = N'{schema}'
            )
            OR (
                SCHEMA_ID(N'rls') IS NOT NULL
                AND EXISTS (
                    SELECT 1
                    FROM sys.objects AS o
                    INNER JOIN sys.sql_expression_dependencies AS d ON d.referencing_id = o.object_id
                    WHERE o.schema_id = SCHEMA_ID(N'rls')
                      AND o.type = N'IF'
                      AND d.is_schema_bound_reference = 1
                      AND (
                          d.referenced_schema_name = N'{schema}'
                          OR OBJECT_SCHEMA_NAME(d.referenced_id) = N'{schema}'
                      )
                )
            )
                THROW 51111, 'Disable and remove [rls].[RlsPolicy_Identity] and its SCHEMABINDING TVFs via scripe db rls apply -m Identity --mode off before running PreserveOperationalUserIdentity, then re-apply --mode enforce.', 1;
            """
        );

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
            ("AdminDelegations", "DelegateAdminId", "DelegateUserId"),
            ("AdminDelegations", "PrincipalAdminId", "PrincipalUserId"),
            ("AdminPasskeys", "AdminId", "UserId"),
            ("AdminPreferences", "AdminId", "UserId"),
            ("AdminRoles", "AdminId", "UserId"),
            ("AdminSecurityProfiles", "AdminId", "UserId"),
            ("AdminSecurityProfiles", "SuccessionCustodianAdminId", "SuccessionCustodianUserId"),
            ("AdminUserGroups", "AdminId", "UserId"),
            ("AdminWorkspaceEntryPreferences", "AdminId", "UserId"),
            ("AdminWorkspacePins", "AdminId", "UserId"),
            ("DeviceRegistrations", "AdminId", "UserId"),
            ("ExternalLogins", "AdminId", "UserId"),
            ("OperationalScopeGrants", "AdminId", "UserId"),
            ("OperationalScopeGrants", "GrantedByAdminId", "GrantedByUserId"),
            ("OperationalScopeGrants", "RevokedByAdminId", "RevokedByUserId"),
            ("OtpCodes", "AdminId", "UserId"),
            ("PasswordResetTokens", "InitiatedByAdminId", "InitiatedByUserId"),
            ("PasswordResetTokens", "TargetAdminId", "TargetUserId"),
            ("PersonalAccessTokens", "AdminId", "UserId"),
            ("QrLoginSessions", "ApprovedByAdminId", "ApprovedByUserId"),
            ("RefreshTokens", "AdminId", "UserId"),
            ("RefreshTokens", "ImpersonatorAdminId", "ImpersonatorUserId"),
            ("ScopeGrants", "AdminId", "UserId"),
            ("ScopeGrants", "GrantedByAdminId", "GrantedByUserId"),
            ("ScopeGrants", "RevokedByAdminId", "RevokedByUserId"),
            ("SettingsAuditLogs", "ChangedByAdminId", "ChangedByUserId"),
            ("TenantMemberships", "AdminId", "UserId"),
            ("TenantMemberships", "GrantedByAdminId", "GrantedByUserId"),
            ("WebAuthnChallenges", "AdminId", "UserId"),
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
                "AdminDelegations",
                "IX_AdminDelegations_DelegateAdminId",
                "IX_UserDelegations_DelegateUserId"
            ),
            (
                "AdminDelegations",
                "IX_AdminDelegations_PrincipalAdminId",
                "IX_UserDelegations_PrincipalUserId"
            ),
            ("AdminDelegations", "IX_AdminDelegations_TenantId", "IX_UserDelegations_TenantId"),
            ("AdminPasskeys", "IX_admin_passkeys_tenant_id", "IX_user_passkeys_tenant_id"),
            ("AdminPasskeys", "IX_AdminPasskeys_AdminId", "IX_UserPasskeys_UserId"),
            ("AdminPasskeys", "IX_AdminPasskeys_CredentialId", "IX_UserPasskeys_CredentialId"),
            ("AdminPreferences", "IX_AdminPreferences_AdminId", "IX_UserPreferences_UserId"),
            ("AdminPreferences", "IX_AdminPreferences_TenantId", "IX_UserPreferences_TenantId"),
            ("AdminRoles", "IX_AdminRoles_AdminId", "IX_UserRoles_UserId"),
            (
                "AdminRoles",
                "IX_AdminRoles_AdminId_RoleId_TenantId",
                "IX_UserRoles_UserId_RoleId_TenantId"
            ),
            ("AdminRoles", "IX_AdminRoles_ExpiresAt", "IX_UserRoles_ExpiresAt"),
            ("AdminRoles", "IX_AdminRoles_IsDeleted", "IX_UserRoles_IsDeleted"),
            ("AdminRoles", "IX_AdminRoles_RoleId", "IX_UserRoles_RoleId"),
            ("AdminRoles", "IX_AdminRoles_TenantId", "IX_UserRoles_TenantId"),
            ("Admins", "IX_Admins_AccountSetupTokenHash", "IX_Users_AccountSetupTokenHash"),
            ("Admins", "IX_Admins_Email", "IX_Users_Email"),
            ("Admins", "IX_Admins_IsActive", "IX_Users_IsActive"),
            ("Admins", "IX_Admins_IsDeleted", "IX_Users_IsDeleted"),
            ("Admins", "IX_Admins_MagicLinkTokenHash", "IX_Users_MagicLinkTokenHash"),
            ("Admins", "IX_Admins_PasswordResetTokenHash", "IX_Users_PasswordResetTokenHash"),
            ("Admins", "IX_Admins_TenantId", "IX_Users_TenantId"),
            ("Admins", "IX_Admins_TenantId_Email", "IX_Users_TenantId_Email"),
            (
                "Admins",
                "IX_Admins_TenantId_IsActive_IsDeleted",
                "IX_Users_TenantId_IsActive_IsDeleted"
            ),
            ("Admins", "IX_Admins_Username", "IX_Users_Username"),
            (
                "AdminSecurityProfiles",
                "IX_AdminSecurityProfiles_AdminId",
                "IX_UserSecurityProfiles_UserId"
            ),
            (
                "AdminSecurityProfiles",
                "IX_AdminSecurityProfiles_TenantId",
                "IX_UserSecurityProfiles_TenantId"
            ),
            ("AdminUserGroups", "IX_AdminUserGroups_AdminId", "IX_UserGroupMemberships_UserId"),
            (
                "AdminUserGroups",
                "IX_AdminUserGroups_AdminId_UserGroupId",
                "IX_UserGroupMemberships_UserId_UserGroupId"
            ),
            (
                "AdminUserGroups",
                "IX_AdminUserGroups_IsDeleted",
                "IX_UserGroupMemberships_IsDeleted"
            ),
            (
                "AdminUserGroups",
                "IX_AdminUserGroups_UserGroupId",
                "IX_UserGroupMemberships_UserGroupId"
            ),
            (
                "AdminWorkspaceEntryPreferences",
                "IX_ADM_WS_ENTRY_ADM_CTX",
                "IX_USR_WS_ENTRY_USR_CTX"
            ),
            ("AdminWorkspaceEntryPreferences", "IX_ADM_WS_ENTRY_DEL", "IX_USR_WS_ENTRY_DEL"),
            ("AdminWorkspaceEntryPreferences", "IX_ADM_WS_ENTRY_MENU", "IX_USR_WS_ENTRY_MENU"),
            ("AdminWorkspaceEntryPreferences", "IX_ADM_WS_ENTRY_WS", "IX_USR_WS_ENTRY_WS"),
            ("AdminWorkspaceEntryPreferences", "UX_ADMIN_WS_ENTRY_PREF", "UX_USER_WS_ENTRY_PREF"),
            (
                "AdminWorkspacePins",
                "IX_AdminWorkspacePins_AdminId_TenantId",
                "IX_UserWorkspacePins_UserId_TenantId"
            ),
            (
                "AdminWorkspacePins",
                "IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId",
                "IX_UserWorkspacePins_UserId_TenantId_WorkspaceId"
            ),
            (
                "AdminWorkspacePins",
                "IX_AdminWorkspacePins_WorkspaceId",
                "IX_UserWorkspacePins_WorkspaceId"
            ),
            (
                "DeviceRegistrations",
                "IX_DeviceRegistrations_AdminId",
                "IX_DeviceRegistrations_UserId"
            ),
            ("ExternalLogins", "IX_ExternalLogins_AdminId", "IX_ExternalLogins_UserId"),
            (
                "OperationalScopeGrants",
                "IX_OperationalScopeGrants_AdminId_TenantId_TargetKind_TargetId_IsRevoked",
                "IX_OperationalScopeGrants_UserId_TenantId_TargetKind_TargetId_IsRevoked"
            ),
            ("OtpCodes", "IX_OtpCodes_AdminId", "IX_OtpCodes_UserId"),
            ("PasswordResetTokens", "IX_PwdResetTok_TargetAdmin", "IX_PwdResetTok_TargetUser"),
            (
                "PersonalAccessTokens",
                "IX_PersonalAccessTokens_AdminId",
                "IX_PersonalAccessTokens_UserId"
            ),
            (
                "QrLoginSessions",
                "IX_QrLoginSessions_ApprovedByAdminId",
                "IX_QrLoginSessions_ApprovedByUserId"
            ),
            ("RefreshTokens", "IX_RefreshTokens_AdminId", "IX_RefreshTokens_UserId"),
            ("ScopeGrants", "IX_ScopeGrants_AdminId", "IX_ScopeGrants_UserId"),
            (
                "ScopeGrants",
                "IX_ScopeGrants_AdminId_PermissionId_IsRevoked",
                "IX_ScopeGrants_UserId_PermissionId_IsRevoked"
            ),
            (
                "SettingsAuditLogs",
                "IX_SettingsAuditLogs_ChangedByAdminId",
                "IX_SettingsAuditLogs_ChangedByUserId"
            ),
            ("TenantMemberships", "IX_TenantMemberships_AdminId", "IX_TenantMemberships_UserId"),
            (
                "TenantMemberships",
                "IX_TenantMemberships_AdminId_MemberTenantId",
                "IX_TenantMemberships_UserId_MemberTenantId"
            ),
            (
                "WebAuthnChallenges",
                "IX_WebAuthnChallenges_AdminId_CeremonyType",
                "IX_WebAuthnChallenges_UserId_CeremonyType"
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
            ("AdminDelegations", "PK_AdminDelegations", "PK_UserDelegations"),
            (
                "AdminDelegations",
                "FK_AdminDelegations_Admins_PrincipalAdminId",
                "FK_UserDelegations_Users_PrincipalUserId"
            ),
            ("AdminPasskeys", "PK_AdminPasskeys", "PK_UserPasskeys"),
            ("AdminPasskeys", "FK_AdminPasskeys_Admins_AdminId", "FK_UserPasskeys_Users_UserId"),
            ("AdminPreferences", "PK_AdminPreferences", "PK_UserPreferences"),
            (
                "AdminPreferences",
                "FK_AdminPreferences_Admins_AdminId",
                "FK_UserPreferences_Users_UserId"
            ),
            ("AdminRoles", "PK_AdminRoles", "PK_UserRoles"),
            ("AdminRoles", "FK_AdminRoles_Admins_AdminId", "FK_UserRoles_Users_UserId"),
            ("AdminRoles", "FK_AdminRoles_Roles_RoleId", "FK_UserRoles_Roles_RoleId"),
            ("AdminRoles", "FK_AdminRoles_Tenants_TenantId", "FK_UserRoles_Tenants_TenantId"),
            ("Admins", "PK_Admins", "PK_Users"),
            ("Admins", "FK_Admins_Tenants_TenantId", "FK_Users_Tenants_TenantId"),
            ("AdminSecurityProfiles", "PK_AdminSecurityProfiles", "PK_UserSecurityProfiles"),
            (
                "AdminSecurityProfiles",
                "FK_AdminSecurityProfiles_Admins_AdminId",
                "FK_UserSecurityProfiles_Users_UserId"
            ),
            ("AdminUserGroups", "PK_AdminUserGroups", "PK_UserGroupMemberships"),
            (
                "AdminUserGroups",
                "FK_AdminUserGroups_Admins_AdminId",
                "FK_UserGroupMemberships_Users_UserId"
            ),
            (
                "AdminUserGroups",
                "FK_AdminUserGroups_UserGroups_UserGroupId",
                "FK_UserGroupMemberships_UserGroups_UserGroupId"
            ),
            (
                "AdminWorkspaceEntryPreferences",
                "PK_AdminWorkspaceEntryPreferences",
                "PK_UserWorkspaceEntryPreferences"
            ),
            (
                "AdminWorkspaceEntryPreferences",
                "FK_AdminWorkspaceEntryPreferences_Admins_AdminId",
                "FK_UserWorkspaceEntryPreferences_Users_UserId"
            ),
            (
                "AdminWorkspaceEntryPreferences",
                "FK_AdminWorkspaceEntryPreferences_MenuItems_MenuItemId",
                "FK_UserWorkspaceEntryPreferences_MenuItems_MenuItemId"
            ),
            (
                "AdminWorkspaceEntryPreferences",
                "FK_AdminWorkspaceEntryPreferences_Workspaces_WorkspaceId",
                "FK_UserWorkspaceEntryPreferences_Workspaces_WorkspaceId"
            ),
            ("AdminWorkspacePins", "PK_AdminWorkspacePins", "PK_UserWorkspacePins"),
            (
                "AdminWorkspacePins",
                "FK_AdminWorkspacePins_Admins_AdminId",
                "FK_UserWorkspacePins_Users_UserId"
            ),
            (
                "AdminWorkspacePins",
                "FK_AdminWorkspacePins_Workspaces_WorkspaceId",
                "FK_UserWorkspacePins_Workspaces_WorkspaceId"
            ),
            (
                "DeviceRegistrations",
                "FK_DeviceRegistrations_Admins_AdminId",
                "FK_DeviceRegistrations_Users_UserId"
            ),
            (
                "ExternalLogins",
                "FK_ExternalLogins_Admins_AdminId",
                "FK_ExternalLogins_Users_UserId"
            ),
            (
                "OperationalScopeGrants",
                "FK_OperationalScopeGrants_Admins_AdminId",
                "FK_OperationalScopeGrants_Users_UserId"
            ),
            ("OtpCodes", "FK_OtpCodes_Admins_AdminId", "FK_OtpCodes_Users_UserId"),
            (
                "PersonalAccessTokens",
                "FK_PersonalAccessTokens_Admins_AdminId",
                "FK_PersonalAccessTokens_Users_UserId"
            ),
            (
                "QrLoginSessions",
                "FK_QrLoginSessions_Admins_ApprovedByAdminId",
                "FK_QrLoginSessions_Users_ApprovedByUserId"
            ),
            ("RefreshTokens", "FK_RefreshTokens_Admins_AdminId", "FK_RefreshTokens_Users_UserId"),
            ("ScopeGrants", "FK_ScopeGrants_Admins_AdminId", "FK_ScopeGrants_Users_UserId"),
            (
                "SettingsAuditLogs",
                "FK_SettingsAuditLogs_Admins_ChangedByAdminId",
                "FK_SettingsAuditLogs_Users_ChangedByUserId"
            ),
            (
                "TenantMemberships",
                "FK_TenantMemberships_Admins_AdminId",
                "FK_TenantMemberships_Users_UserId"
            ),
            (
                "WebAuthnChallenges",
                "FK_WebAuthnChallenges_Admins_AdminId",
                "FK_WebAuthnChallenges_Users_UserId"
            ),
        ];

        foreach (var (table, original, current) in constraints)
        {
            // EF has no RenameConstraint operation. Only fixed identifiers above are used.
            var source = reverse ? current : original;
            var target = reverse ? original : current;
            migrationBuilder.Sql(
                $"EXEC sys.sp_rename N'[{schema}].[{source}]', N'{target}', N'OBJECT';"
            );
        }

        if (!reverse)
        {
            // VETO-5 (#80): Non-destructively revoke active pre-cutover operational refresh tokens
            // so fresh sign-in is required on the P02 principal contract. CustomerAccount rows stay untouched.
            migrationBuilder.Sql(
                $"""
                UPDATE [{schema}].[RefreshTokens]
                SET [RevokedAt] = SYSUTCDATETIME(),
                    [RevokedReason] = N'P02 principal cutover - fresh sign-in required'
                WHERE ([UserId] IS NOT NULL OR [ImpersonatorUserId] IS NOT NULL)
                  AND [RevokedAt] IS NULL;
                """
            );
        }
    }
}
