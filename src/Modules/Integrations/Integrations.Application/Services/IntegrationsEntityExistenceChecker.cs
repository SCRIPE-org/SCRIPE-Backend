using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Application.Services;

/// <summary>
/// Tenant scoping is handled by each repository's underlying DbContext (automatic EF query
/// filter on the entity's own TenantId column, same as every other read in this module) --
/// the explicit tenantId parameter is accepted for interface consistency but the ambient
/// filter already does the real enforcement. ApiKey.TenantId is non-nullable (simple case).
/// WebhookSubscription.TenantId is nullable -- null means System scope, i.e. a genuine
/// platform-level record visible to every tenant (see Core.Domain.Entities.WebhookSubscription's
/// own doc comment and its Scope enum) -- and the ambient filter's "TenantId is null OR
/// TenantId == CurrentTenantId" disjunct (BaseDbContext.ApplyTenantFilters) already surfaces
/// those System-scoped rows to every tenant, and exclusively those rows to a caller with no
/// tenant context, same pattern as PartyKernelEntityExistenceChecker.
/// IWebhookRepository.GetByIdAsync is itself documented as "filtered to the ambient tenant
/// context", so no extra handling is needed here.
/// </summary>
public sealed class IntegrationsEntityExistenceChecker(
    IRepository<ApiKey, Guid> apiKeys,
    IWebhookRepository webhooks
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["integrations.api-key", "integrations.webhook-subscription"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "integrations.api-key" => await apiKeys.GetByIdAsync(entityId, ct) is not null,
            "integrations.webhook-subscription" => await webhooks.GetByIdAsync(entityId, ct)
                is not null,
            _ => false,
        };
    }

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
            "integrations.api-key" => (await apiKeys.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            // IWebhookRepository does not derive from IRepository<TEntity,TId> (it's a
            // hand-rolled interface), so it has no FindAsync to translate into a single
            // WHERE Id IN (...) query -- fall back to a SEQUENTIAL per-id GetByIdAsync loop
            // instead. Still N round trips, but never concurrent ones, so it does not
            // reproduce the "second operation on this context instance" bug this method
            // exists to fix.
            "integrations.webhook-subscription" => await FindExistingSequentiallyAsync(
                entityIds,
                webhooks.GetByIdAsync,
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
