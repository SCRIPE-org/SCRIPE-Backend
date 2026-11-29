using Core.Application.Abstractions;

namespace Identity.Application.Events;

/// <summary>
/// Evicts verified custom-domain origin caches across a parent tenant and its cascaded descendants.
/// </summary>
internal static class TenantOriginEvictionHelper
{
    internal static async Task EvictTenantHierarchyAsync(
        this IVerifiedOriginEvaluator? evaluator,
        Guid tenantId,
        IEnumerable<Guid>? descendantTenantIds,
        CancellationToken ct
    )
    {
        if (evaluator is null)
            return;

        await evaluator.EvictTenantDomainsAsync(tenantId, ct);
        if (descendantTenantIds is null)
            return;

        foreach (var childId in descendantTenantIds)
        {
            await evaluator.EvictTenantDomainsAsync(childId, ct);
        }
    }
}
