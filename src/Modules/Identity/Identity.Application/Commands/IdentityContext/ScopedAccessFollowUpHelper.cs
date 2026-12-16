using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Executes post-commit cache invalidation, operational-scope stamp bumps, and in-process domain
/// notifications for <see cref="ScopeGrant"/> mutations while insulating the committed response
/// (and persisted Outbox backup event) from transient Redis or notification failures.
/// </summary>
internal static class ScopedAccessFollowUpHelper
{
    internal static Task ExecuteGrantFollowUpAsync(
        ScopeGrant grant,
        IAdminPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    ) =>
        ExecuteFollowUpAsync(
            grant.AdminId,
            grant.TenantId,
            new DomainEventNotification<ScopedAccessGrantedEvent>(
                new ScopedAccessGrantedEvent(
                    AdminId: grant.AdminId,
                    PermissionId: grant.PermissionId,
                    Scope: grant.Scope,
                    GrantedByAdminId: grant.GrantedByAdminId,
                    ExpiresAt: grant.ExpiresAt,
                    TenantId: grant.TenantId
                )
            ),
            nameof(ScopedAccessGrantedEvent),
            permissionCache,
            scopeCacheStamp,
            publisher,
            logger
        );

    internal static Task ExecuteRevocationFollowUpAsync(
        ScopeGrant grant,
        Guid revokedByAdminId,
        IAdminPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    ) =>
        ExecuteFollowUpAsync(
            grant.AdminId,
            grant.TenantId,
            new DomainEventNotification<ScopedAccessRevokedEvent>(
                new ScopedAccessRevokedEvent(
                    AdminId: grant.AdminId,
                    PermissionId: grant.PermissionId,
                    RevokedByAdminId: revokedByAdminId,
                    TenantId: grant.TenantId
                )
            ),
            nameof(ScopedAccessRevokedEvent),
            permissionCache,
            scopeCacheStamp,
            publisher,
            logger
        );

    private static async Task ExecuteFollowUpAsync(
        Guid adminId,
        Guid? tenantId,
        INotification notification,
        string eventName,
        IAdminPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    )
    {
        permissionCache.InvalidateAdmin(adminId);

        if (
            scopeCacheStamp is not null
            && tenantId is Guid scopeTenantId
            && scopeTenantId != Guid.Empty
        )
        {
            try
            {
                await scopeCacheStamp.BumpAsync(adminId, scopeTenantId, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    ex,
                    "Transient operational-scope stamp bump failure after ScopeGrant commit for Admin {AdminId} in Tenant {TenantId}; durable Outbox replay will reconcile.",
                    adminId,
                    scopeTenantId
                );
            }
        }

        try
        {
            await publisher.Publish(notification, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                ex,
                "Transient {EventName} in-process publish failure for Admin {AdminId}; durable Outbox message remains queued.",
                eventName,
                adminId
            );
        }
    }
}
