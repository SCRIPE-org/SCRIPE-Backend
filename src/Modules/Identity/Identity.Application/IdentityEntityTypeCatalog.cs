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
    }
}
