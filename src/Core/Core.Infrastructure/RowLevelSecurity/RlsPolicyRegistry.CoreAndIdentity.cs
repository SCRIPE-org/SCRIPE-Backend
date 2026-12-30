using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Declarative RLS policy classifications for the Core, Identity, OrganizationCore, and Contacts modules.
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

        // IDENTITY (49 domain entities + 3 shared = 52)
        builder.Strict(
            "Identity",
            "OperationalScopeGrant",
            "TenantDomain",
            "TenantPermission",
            "TenantSettings",
            "CustomerAccount"
        );
        builder.HybridSovereign(
            "Identity",
            "User",
            "UserDelegation",
            "UserPreference",
            "UserRole",
            "UserSecurityProfile",
            "UserWorkspacePin",
            "PersonalAccessToken",
            "DeviceRegistration",
            "RefreshToken",
            "OtpCode",
            "UserPasskey",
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
            "SignupSession"
        );
        builder.InheritedRead("Identity", "Role");
        builder.InheritedRead("Identity", "UserGroup");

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

        builder.Child("Identity", "UserGroupMembership", "User", "UserId");
        builder.Child("Identity", "UserWorkspaceEntryPreference", "User", "UserId");
        builder.Child(
            "Identity",
            "ExternalLogin",
            "User",
            "UserId",
            secondaryParent: new RlsParentHopSpec("CustomerAccount", "CustomerAccountId")
        );
        builder.Child(
            "Identity",
            "NotificationPreference",
            "User",
            "UserId",
            secondaryParent: new RlsParentHopSpec("CustomerAccount", "UserId")
        );
        builder.Child(
            "Identity",
            "PasswordHistory",
            "User",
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
            "User",
            "UserId",
            allowPlatformScope: false,
            notes: "UserId is nullable for discoverable passkeys; NULL UserId rows are strictly denied unless PreAuthLookup/bypass is active."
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

        // CONTACTS (12 domain entities + 3 shared = 15; HybridStrict per P03 R2 map)
        builder.Strict(
            "Contacts",
            "ContactPointCreateReceipt",
            "OrganizationProfileCreateReceipt",
            "PersonProfileCreateReceipt",
            "ContactTenantUsage"
        );
        builder.Hybrid(
            "Contacts",
            "ContactPoint",
            "ContactMergeCandidate",
            "Contact",
            "OrganizationProfile",
            "PersonProfile",
            "ContactRelationship",
            "ContactRole",
            "ContactLookupSearchTerm"
        );
    }
}
