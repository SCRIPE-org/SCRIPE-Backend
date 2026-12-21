using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Represents the IdentityEntityExistenceChecker type.
/// </summary>
public sealed class IdentityEntityExistenceChecker(
    ICustomerAccountRepository users,
    IUserGroupRepository userGroups,
    ILoginThemeRepository themes,
    IAdminRepository admins
) : IEntityExistenceChecker
{
    /// <summary>Gets the entity type keys handled by this existence checker.</summary>
    public IReadOnlyList<string> HandledKeys { get; } =
    ["identity.customer-account", "identity.user-group", "identity.theme", "identity.admin"];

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
            "identity.customer-account" => await users.GetByIdAsync(entityId, ct) is not null,
            "identity.user-group" => await userGroups.GetByIdAsync(entityId, ct) is not null,
            // LoginTheme is a shared marketplace catalog row, not tenant-scoped -- there is
            // no TenantId column/filter to apply, so tenantId is unused here.
            // Note: LoginTheme is globally scoped across tenants. If an entity-reference custom field
            // targets "identity.theme" as a reference, verification must account for global visibility
            // since existence answers "does this row exist" rather than "does it belong to the caller's tenant".
            "identity.theme" => await themes.GetByIdAsync(entityId, ct) is not null,
            // Admin: Uses IgnoreQueryFilters so upper/platform admins can verify existence across tenants,
            // with explicit tenantId scoping when a tenantId is provided.
            "identity.admin" => await admins.ExistsIgnoreFiltersAsync(entityId, tenantId, ct),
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
                await users.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "identity.user-group" => (await userGroups.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            // ILoginThemeRepository does not derive from IRepository<TEntity,TId> (it's a
            // hand-rolled marketplace-query interface), so it has no FindAsync to translate
            // into a single WHERE Id IN (...) query -- fall back to a SEQUENTIAL per-id
            // GetByIdAsync loop instead. This is still N round trips, but never concurrent
            // ones, so it does not reproduce the "second operation on this context instance"
            // bug this method exists to fix; it is just not a single-query batch like the
            // other arms above.
            "identity.theme" => await FindExistingSequentiallyAsync(
                entityIds,
                themes.GetByIdAsync,
                ct
            ),
            "identity.admin" => await admins.GetExistingIdsIgnoreFiltersAsync(
                entityIds,
                tenantId,
                ct
            ),
            _ => [],
        };

        return found.ToHashSet();
    }

    private static async Task<List<Guid>> FindExistingSequentiallyAsync<T>(
        IReadOnlyCollection<Guid> entityIds,
        Func<Guid, CancellationToken, Task<T?>> getByIdAsync,
        CancellationToken ct
    )
        where T : class
    {
        var found = new List<Guid>(entityIds.Count);
        foreach (var id in entityIds)
        {
            if (await getByIdAsync(id, ct) is not null)
            {
                found.Add(id);
            }
        }
        return found;
    }
}
