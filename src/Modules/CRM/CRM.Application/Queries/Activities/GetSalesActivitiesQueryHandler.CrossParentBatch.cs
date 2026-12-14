using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Activities;

/// <summary>
/// Batched cross-parent visibility evaluation for <see cref="GetSalesActivitiesQueryHandler"/>.
/// </summary>
public sealed partial class GetSalesActivitiesQueryHandler
{
    private async Task<Dictionary<Guid, bool>> EvaluateCrossParentVisibilityAsync<TEntity>(
        List<Guid> ids,
        Guid tenantId,
        Guid callerUserId,
        IReadOnlyCollection<Guid> callerTeamIds,
        DateTime utcNow,
        CrmGrantEntityType entityType,
        CrmActiveGrants fallbackGrants,
        Func<
            IReadOnlyCollection<Guid>,
            CancellationToken,
            Task<IReadOnlyDictionary<Guid, TEntity>?>
        > getByIdsAsync,
        Func<Guid, CancellationToken, Task<TEntity?>> getByIdAsync,
        CancellationToken ct
    )
        where TEntity : class, ICrmScopedRecord
    {
        var allowed = new Dictionary<Guid, bool>(ids.Count);
        if (ids.Count == 0)
            return allowed;

        var grants = await _visibilityPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerUserId,
            utcNow,
            entityType,
            ct
        ) ?? fallbackGrants;

        var batched = await getByIdsAsync(ids, ct);
        if (batched is IDictionary<Guid, TEntity>)
        {
            foreach (var id in ids)
            {
                allowed[id] =
                    batched.TryGetValue(id, out var entity)
                    && !entity.IsDeleted
                    && entity.TenantId == tenantId
                    && _visibilityPolicy.IsVisible(
                        entity,
                        tenantId,
                        callerUserId,
                        callerTeamIds,
                        grants
                    );
            }
            return allowed;
        }

        // Mock-safe fallback when test doubles stub single-record GetByIdAsync without GetByIdsAsync.
        foreach (var id in ids)
        {
            var entity = await getByIdAsync(id, ct);
            allowed[id] =
                entity != null
                && !entity.IsDeleted
                && entity.TenantId == tenantId
                && _visibilityPolicy.IsVisible(
                    entity,
                    tenantId,
                    callerUserId,
                    callerTeamIds,
                    grants
                );
        }

        return allowed;
    }
}
