using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

public sealed class IdentityEntityExistenceChecker(
    IUserRepository users,
    IUserGroupRepository userGroups,
    ILoginThemeRepository themes
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["identity.user", "identity.user-group", "identity.theme"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            // Tenant scoping is handled by the ambient EF query filter on TenantId
            // (reflection-based on the property name, not on ITenantAwareEntity -- the
            // entity doesn't implement that marker interface, but the filter applies to
            // it anyway). The explicit tenantId parameter is unused here for the same
            // reason it's unused in every other module's checker in this plan.
            "identity.user" => await users.GetByIdAsync(entityId, ct) is not null,
            "identity.user-group" => await userGroups.GetByIdAsync(entityId, ct) is not null,
            // LoginTheme is a shared marketplace catalog row, not tenant-scoped -- there is
            // no TenantId column/filter to apply, so tenantId is unused here for a different
            // reason than the two entities above (no ambient filter exists to defer to).
            "identity.theme" => await themes.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
