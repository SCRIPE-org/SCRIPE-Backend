using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Represents the IdentityEntityExistenceChecker type.
/// </summary>
public sealed class IdentityEntityExistenceChecker(
    ICustomerAccountRepository customerAccounts,
    IUserGroupRepository userGroups,
    IUserRepository users
) : IEntityExistenceChecker
{
    /// <summary>Gets the entity type keys handled by this existence checker.</summary>
    public IReadOnlyList<string> HandledKeys { get; } =
    ["identity.customer-account", "identity.user-group", "identity.user"];

    /// <summary>Checks whether the specified identity entity exists within the tenant context.</summary>
    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            // Tenant scoping is handled by the ambient EF query filter on TenantId
            // (reflection-based on the property name, not on ITenantAwareEntity -- the
            // entity doesn't implement that marker interface, but the filter applies to
            // it anyway). The explicit tenantId parameter is unused here for the same
            // reason it's unused in every other module's checker in this plan.
            "identity.customer-account" => await customerAccounts.GetByIdAsync(entityId, ct) is not null,
            "identity.user-group" => await userGroups.GetByIdAsync(entityId, ct) is not null,
            // User: Uses IgnoreQueryFilters so upper/platform users can verify existence across tenants,
            // with explicit tenantId scoping when a tenantId is provided.
            "identity.user" => await users.ExistsIgnoreFiltersAsync(entityId, tenantId, ct),
            _ => false,
        };
    }

    /// <summary>Returns the subset of requested entity identifiers that exist within the tenant context.</summary>
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "identity.customer-account" => (
                await customerAccounts.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "identity.user-group" => (await userGroups.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "identity.user" => await users.GetExistingIdsIgnoreFiltersAsync(
                entityIds,
                tenantId,
                ct
            ),
            _ => [],
        };

        return found.ToHashSet();
    }
}
