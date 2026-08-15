using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

public sealed class IdentityEntityExistenceChecker(
    IUserRepository users,
    IUserGroupRepository userGroups,
    ILoginThemeRepository themes,
    IAdminRepository admins
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
        ["identity.user", "identity.user-group", "identity.theme", "identity.admin"];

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
            // By design, verified 2026-08-15 (CustomFields Wave 0 stabilization) -- NOT a
            // live defect. Becomes load-bearing if a future entity-reference value type
            // (design doc §4.5, Wave 4) ever considers "identity.theme" as a reference
            // target: a reference picker must not be allowed to target an entity type with
            // no tenant scoping, since existence here answers "does this row exist" but
            // never "does it belong to the caller's tenant".
            "identity.theme" => await themes.GetByIdAsync(entityId, ct) is not null,
            // Admin: same ambient tenant-scoping story as identity.user for tenant-bound
            // admins. Super admins have a null TenantId and sit outside any tenant filter,
            // same caveat as the Tenant-row exclusion note in IdentityEntityTypeCatalog.
            "identity.admin" => await admins.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey, IReadOnlyCollection<Guid> entityIds, Guid? tenantId, CancellationToken ct)
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "identity.user" => (await users.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id).ToList(),
            "identity.user-group" => (await userGroups.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id).ToList(),
            // ILoginThemeRepository does not derive from IRepository<TEntity,TId> (it's a
            // hand-rolled marketplace-query interface), so it has no FindAsync to translate
            // into a single WHERE Id IN (...) query -- fall back to a SEQUENTIAL per-id
            // GetByIdAsync loop instead. This is still N round trips, but never concurrent
            // ones, so it does not reproduce the "second operation on this context instance"
            // bug this method exists to fix; it is just not a single-query batch like the
            // other arms above.
            "identity.theme" => await FindExistingSequentiallyAsync(entityIds, themes.GetByIdAsync, ct),
            "identity.admin" => (await admins.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id).ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }

    private static async Task<List<Guid>> FindExistingSequentiallyAsync<T>(
        IReadOnlyCollection<Guid> entityIds,
        Func<Guid, CancellationToken, Task<T?>> getByIdAsync,
        CancellationToken ct)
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
