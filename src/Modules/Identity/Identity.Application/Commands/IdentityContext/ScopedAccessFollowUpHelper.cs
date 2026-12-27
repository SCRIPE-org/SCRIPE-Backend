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
        IUserPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    ) =>
        ExecuteFollowUpAsync(
            grant.UserId,
            grant.TenantId,
            new DomainEventNotification<ScopedAccessGrantedEvent>(
                new ScopedAccessGrantedEvent(
                    UserId: grant.UserId,
                    PermissionId: grant.PermissionId,
                    Scope: grant.Scope,
                    GrantedByUserId: grant.GrantedByUserId,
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
        Guid revokedByUserId,
        IUserPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    ) =>
        ExecuteFollowUpAsync(
            grant.UserId,
            grant.TenantId,
            new DomainEventNotification<ScopedAccessRevokedEvent>(
                new ScopedAccessRevokedEvent(
                    UserId: grant.UserId,
                    PermissionId: grant.PermissionId,
                    RevokedByUserId: revokedByUserId,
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
        Guid userId,
        Guid? tenantId,
        INotification notification,
        string eventName,
        IUserPermissionCache permissionCache,
        IOperationalScopeCacheStampService? scopeCacheStamp,
        IPublisher publisher,
        ILogger? logger
    )
    {
        permissionCache.InvalidateUser(userId);

        if (
            scopeCacheStamp is not null
            && tenantId is Guid scopeTenantId
            && scopeTenantId != Guid.Empty
        )
        {
            try
            {
                await scopeCacheStamp.BumpAsync(userId, scopeTenantId, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    ex,
                    "Transient operational-scope stamp bump failure after ScopeGrant commit for User {UserId} in Tenant {TenantId}; durable Outbox replay will reconcile.",
                    userId,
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
                "Transient {EventName} in-process publish failure for User {UserId}; durable Outbox message remains queued.",
                eventName,
                userId
            );
        }
    }
}
