using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Events;
using Core.Domain.Events;

namespace Identity.Application.Events;

/// <summary>
/// Evicts tenant-scoped <c>TenantSettings:</c> caches across the mutated tenant and its
/// hierarchy descendants so inherited security policy caches reflect parent updates immediately.
/// </summary>
public sealed class TenantSettingsChangedCacheInvalidationHandler
    : IDomainEventHandler<TenantSettingsChangedEvent>
{
    private readonly ICacheService? _cacheService;
    private readonly ITenantHierarchyService? _tenantHierarchy;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantSettingsChangedCacheInvalidationHandler"/>.
    /// </summary>
    public TenantSettingsChangedCacheInvalidationHandler(
        ICacheService? cacheService = null,
        ITenantHierarchyService? tenantHierarchy = null
    )
    {
        _cacheService = cacheService;
        _tenantHierarchy = tenantHierarchy;
    }

    /// <inheritdoc />
    public async Task Handle(
        DomainEventNotification<TenantSettingsChangedEvent> notification,
        CancellationToken ct
    )
    {
        if (_cacheService is null || notification.Event.TenantId == Guid.Empty)
        {
            return;
        }

        var tenantId = notification.Event.TenantId;
        await InvalidateTenantSettingsNodeAsync(tenantId, ct);

        if (_tenantHierarchy is null)
        {
            return;
        }

        var descendants = await _tenantHierarchy.GetDescendantIdsAsync(tenantId, ct);
        foreach (var childId in descendants.Distinct())
        {
            if (childId != Guid.Empty)
            {
                await InvalidateTenantSettingsNodeAsync(childId, ct);
            }
        }
    }

    private async Task InvalidateTenantSettingsNodeAsync(Guid tenantId, CancellationToken ct)
    {
        await CacheGenerationFence.BumpGenerationAsync(
            _cacheService!,
            CacheGenerationFence.BuildTenantSettingsGenerationKey(tenantId),
            ct: ct
        );
        await _cacheService!.RemoveByPrefixAsync(
            TenantCacheScope.BuildScopedPrefix(tenantId, "TenantSettings:"),
            ct
        );
    }
}
