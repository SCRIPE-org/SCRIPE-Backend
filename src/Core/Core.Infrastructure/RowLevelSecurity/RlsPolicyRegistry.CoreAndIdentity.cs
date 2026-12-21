using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Declarative RLS policy classifications for the Core, Identity, OrganizationCore, and PartyKernel modules.
/// </summary>
internal static class RlsCoreAndIdentityManifest
{
    public static void Register(RlsManifestBuilder builder)
    {
        // CORE (1 domain/infra entity + 3 shared = 4)
        builder.Add(
            new RlsEntityPolicySpec(
                "CoreSequenceCounter",
                "Core",
                RlsTableTier.PlatformInfraTenantScoped,
                TenantIdColumnClrName: "TenantId",
                PlatformEmptyGuidScoped: true,
                Notes: "Durable multi-DB sequence counters (Guid.Empty = platform scope)."
            )
        );

        // IDENTITY (55 domain entities + 3 shared = 58)
        builder.Strict(
            "Identity",
            "LoginThemePurchase",
            "OperationalScopeGrant",
            "TenantDomain",
            "TenantPermission",
            "TenantSettings",
            "TenantThemeFavorite",
            "ThemeApplyLog",
            "CustomerAccount"
        );
        builder.HybridSovereign(
            "Identity",
            "Admin",
            "AdminDelegation",
            "AdminPreference",
            "AdminRole",
            "AdminSecurityProfile",
            "AdminWorkspacePin",
            "PersonalAccessToken",
            "DeviceRegistration",
            "RefreshToken",
            "OtpCode",
            "AdminPasskey",
            "ScopeGrant"
        );
        builder.Hybrid(
            "Identity",
            "AuditLog",
            "IdentityProvider",
            "NotificationDispatchRecord",
            "OAuthApplication",
            "UserNotification",
            "QrLoginSession",
            "SettingsAuditLog",
            "SignupSession",
            "TenantMenuOverride"
        );
        builder.InheritedRead("Identity", "Role");
        builder.InheritedRead("Identity", "UserGroup");
        builder.InheritedRead("Identity", "DashboardPreset");

        builder.Add(
            new RlsEntityPolicySpec(
                "PasswordResetToken",
                "Identity",
                RlsTableTier.CrossTenantIdentity,
                TenantIdColumnClrName: "ScopedTenantId",
                AllowSovereignHomeTenant: true,
                Notes: "Cross-tenant password recovery token scoped via ScopedTenantId or PreAuthLookup elevation."
            )
        );
        builder.Add(
            new RlsEntityPolicySpec(
                "TenantMembership",
                "Identity",
                RlsTableTier.CrossTenantIdentity,
                TenantIdColumnClrName: "MemberTenantId",
                AllowSovereignHomeTenant: true,
                Notes: "Cross-tenant standing membership grant scoped via MemberTenantId."
            )
        );

        builder.Child("Identity", "AdminUserGroup", "Admin", "AdminId");
        builder.Child("Identity", "AdminWorkspaceEntryPreference", "Admin", "AdminId");
        builder.Child(
            "Identity",
            "ExternalLogin",
            "Admin",
            "AdminId",
            secondaryParent: new RlsParentHopSpec("CustomerAccount", "CustomerAccountId")
        );
        builder.Child(
            "Identity",
            "NotificationPreference",
            "Admin",
            "UserId",
            secondaryParent: new RlsParentHopSpec("CustomerAccount", "UserId")
        );
        builder.Child(
            "Identity",
            "PasswordHistory",
            "Admin",
            "PrincipalId",
            secondaryParent: new RlsParentHopSpec("CustomerAccount", "PrincipalId")
        );
        builder.Child("Identity", "RoleMenuItem", "Role", "RoleId");
        builder.Child("Identity", "RolePermission", "Role", "RoleId");
        builder.Child("Identity", "RoleWorkspaceEntryPolicy", "Role", "RoleId");
        builder.Child("Identity", "UserGroupRestriction", "UserGroup", "UserGroupId");
        builder.Child("Identity", "UserGroupRole", "UserGroup", "UserGroupId");
        builder.Child(
            "Identity",
            "WebAuthnChallenge",
            "Admin",
            "AdminId",
            allowPlatformScope: false,
            notes: "AdminId is nullable for discoverable passkeys; NULL AdminId rows are strictly denied unless PreAuthLookup/bypass is active."
        );

        builder.PlatformOnly(
            "Identity",
            "OpenIddictEntityFrameworkCoreApplication",
            "OpenIddictEntityFrameworkCoreAuthorization",
            "OpenIddictEntityFrameworkCoreToken"
        );
        builder.PlatformGlobalWriteFenced(
            "Identity",
            "Tenant",
            "LoginTheme",
            "MenuItem",
            "Permission",
            "SystemSettings",
            "Workspace",
            "OpenIddictEntityFrameworkCoreScope"
        );

        // ORGANIZATIONCORE (8 domain entities + 3 shared = 11)
        builder.Strict("OrganizationCore", "TeamMembership");
        builder.Hybrid(
            "OrganizationCore",
            "Branch",
            "BusinessUnit",
            "Department",
            "LegalEntity",
            "Site",
            "Team",
            "BranchSearchTerm"
        );

        // PARTYKERNEL (12 domain entities + 3 shared = 15)
        builder.Strict(
            "PartyKernel",
            "ContactPointCreateReceipt",
            "PartyOrganizationCreateReceipt",
            "PartyPersonCreateReceipt",
            "PartyTenantUsage"
        );
        builder.Hybrid(
            "PartyKernel",
            "ContactPoint",
            "MergeCandidate",
            "Party",
            "PartyOrganization",
            "PartyPerson",
            "PartyRelationship",
            "PartyRole",
            "PartyLookupSearchTerm"
        );
    }
}
