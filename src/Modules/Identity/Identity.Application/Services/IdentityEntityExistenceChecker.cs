using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

public sealed class IdentityEntityExistenceChecker(
    IAdminRepository admins,
    IUserRepository users,
    ITenantRepository tenants
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["identity.admin", "identity.user", "identity.tenant"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            // Admin/User: tenant scoping is handled by the ambient EF query
            // filter on TenantId (reflection-based on the property name, not
            // on ITenantAwareEntity -- neither entity implements that marker
            // interface, but the filter applies to them anyway). The explicit
            // tenantId parameter is unused here for the same reason it's
            // unused in every other module's checker in this plan.
            "identity.admin" => await admins.GetByIdAsync(entityId, ct) is not null,
            "identity.user" => await users.GetByIdAsync(entityId, ct) is not null,
            // Tenant: structurally different from every other key in this
            // plan. Tenant has no TenantId property at all -- a tenant row
            // isn't scoped to ANOTHER tenant, so no ambient filter is ever
            // installed on this DbSet. This lookup is global by the nature
            // of what the entity is, not because tenant scoping was skipped.
            "identity.tenant" => await tenants.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
