using Core.Application.Abstractions;

namespace Identity.Application;

public sealed class IdentityEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("identity.admin", "Identity", "Admin", "المسؤول", "admins");
        registry.Register("identity.user", "Identity", "User", "المستخدم", "users");
        registry.Register("identity.tenant", "Identity", "Tenant", "المستأجر", "tenants");
    }
}
