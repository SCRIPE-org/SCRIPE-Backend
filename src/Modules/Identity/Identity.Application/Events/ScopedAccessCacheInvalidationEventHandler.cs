using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Events;
using Identity.Domain.Events;

namespace Identity.Application.Events;

/// <summary>
/// Outbox-backed and in-process handler for <see cref="ScopedAccessGrantedEvent"/> and
/// <see cref="ScopedAccessRevokedEvent"/> so permission caches, navigation stamps, and
/// operational-scope stamps converge idempotently even after transient Redis failures.
/// </summary>
public sealed class ScopedAccessCacheInvalidationEventHandler
    : IDomainEventHandler<ScopedAccessGrantedEvent>,
        IDomainEventHandler<ScopedAccessRevokedEvent>
{
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ICacheService? _cacheService;

    /// <summary>
    /// Initializes a new instance of <see cref="ScopedAccessCacheInvalidationEventHandler"/>.
    /// </summary>
    public ScopedAccessCacheInvalidationEventHandler(
        IAdminPermissionCache? permissionCache = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        INavigationCacheStampService? navCacheStampService = null,
        ICacheService? cacheService = null
    )
    {
        _permissionCache = permissionCache;
        _scopeCacheStamp = scopeCacheStamp;
        _navCacheStampService = navCacheStampService;
        _cacheService = cacheService;
    }

    /// <inheritdoc />
    public Task Handle(
        DomainEventNotification<ScopedAccessGrantedEvent> notification,
        CancellationToken ct
    ) => InvalidateAsync(notification.Event.AdminId, notification.Event.TenantId, ct);

    /// <inheritdoc />
    public Task Handle(
        DomainEventNotification<ScopedAccessRevokedEvent> notification,
        CancellationToken ct
    ) => InvalidateAsync(notification.Event.AdminId, notification.Event.TenantId, ct);

    private async Task InvalidateAsync(Guid adminId, Guid? tenantId, CancellationToken ct)
    {
        _permissionCache?.InvalidateAdmin(adminId);

        if (_navCacheStampService is not null)
        {
            await _navCacheStampService.BumpUserAsync(adminId, ct);
        }

        if (tenantId is Guid scopeTenantId && scopeTenantId != Guid.Empty)
        {
            if (_scopeCacheStamp is not null)
            {
                await _scopeCacheStamp.BumpAsync(adminId, scopeTenantId, ct);
            }

            if (_cacheService is not null)
            {
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(scopeTenantId, "OperationalScopes:"),
                    ct
                );
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(scopeTenantId, "Permissions:"),
                    ct
                );
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(scopeTenantId, "Admin:"),
                    ct
                );
            }
        }
    }
}
