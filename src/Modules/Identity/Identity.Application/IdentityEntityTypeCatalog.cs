using Core.Application.Abstractions;

namespace Identity.Application;

public sealed class IdentityEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        // Admin and Tenant are deliberately NOT registered here: both are platform/identity
        // infrastructure (auth accounts, the tenant row itself), not tenant-owned business
        // data -- they fail the design doc's D7 exclusion test the same way
        // Entitlements.Edition/Feature/etc. do. Registering them let a platform admin pick
        // them in the Custom Fields entity-type dropdown with no sane quota to check against.
        registry.Register("identity.user", "Identity", "User", "المستخدم", "users");

        // UserGroup: tenant-owned business data (a tenant's own batch-permission
        // groupings of its admins) -- real screen at
        // src/modules/admin/identity/user-groups in the frontend. Passes the D7
        // exclusion test Admin/Tenant above fail.
        registry.Register("identity.user-group", "Identity", "User Group", "مجموعة المستخدمين", "user_groups");

        // Theme: shared marketplace catalog row (LoginTheme), curated by platform
        // admins via the system-admin-only ThemeManagementView/SaveAsThemeModal/
        // ThemeDetailModal screens. Registered so those screens can attach custom
        // fields to a theme the same way other admin catalogs do; the "themes.*"
        // permissions guarding it are PlatformOnly (see IdentityPermissionProvider).
        registry.Register("identity.theme", "Identity", "Theme", "السمة", "themes");
    }
}
