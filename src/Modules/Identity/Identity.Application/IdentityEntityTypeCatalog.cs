using Core.Application.Abstractions;

namespace Identity.Application;

/// <summary>
/// Represents the IdentityEntityTypeCatalog type.
/// </summary>
public sealed class IdentityEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "identity.customer-account",
            "Identity",
            "Customer Account",
            "حساب العميل",
            "customer-accounts"
        );

        // Admin: confirmed real and distinct from User -- its own DbSet/table
        // (Identity.Domain/Entities/Admin.cs), same credential surface as User
        // (password hash, 2FA, backup codes), a full CRUD screen already
        // (AdminsView.tsx). An earlier version of this file excluded Admin
        // alongside Tenant as "platform/identity infrastructure" -- that
        // rationale didn't survive scrutiny once checked against User, which
        // carries the identical infrastructure and IS registered. Reversed
        // deliberately, 2026-08-14, after confirming the structural evidence.
        // TenantId is nullable (a super admin has none); existence lookup
        // defers to the same ambient tenant-scoping pattern as identity.customer-account.
        registry.Register("identity.admin", "Identity", "Admin", "المسؤول", "admins");

        // Tenant is deliberately NOT registered here, and this exclusion still
        // stands: it is platform/identity infrastructure (the tenant row
        // itself, the container every tenant's data lives inside), not an
        // instance of tenant-owned business data -- fails the design doc's D7
        // exclusion test the same way Entitlements.Edition/Feature do. This is
        // a different case from Admin above: there is exactly one Tenant row
        // per tenant, not a collection a tenant creates many of.

        // UserGroup: tenant-owned business data (a tenant's own batch-permission
        // groupings of its admins) -- real screen at
        // src/modules/admin/identity/user-groups in the frontend. Passes the D7
        // exclusion test Admin/Tenant above fail.
        registry.Register(
            "identity.user-group",
            "Identity",
            "User Group",
            "مجموعة المستخدمين",
            "user_groups"
        );

        // Theme: shared marketplace catalog row (LoginTheme), curated by platform
        // admins via the system-admin-only ThemeManagementView/SaveAsThemeModal/
        // ThemeDetailModal screens. Registered so those screens can attach custom
        // fields to a theme the same way other admin catalogs do; the "themes.*"
        // permissions guarding it are PlatformOnly (see IdentityPermissionProvider).
        registry.Register("identity.theme", "Identity", "Theme", "السمة", "themes");
    }
}
