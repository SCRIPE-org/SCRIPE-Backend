using Core.Application.Abstractions;
using Core.Application.Events;
using OrganizationCore.Domain.Events;

namespace OrganizationCore.Application.Events;

/// <summary>
/// Outbox-backed and in-process handler for <see cref="TeamMembershipScopeChangedEvent"/> so
/// operational-scope and personal navigation cache stamps converge idempotently after commit.
/// </summary>
public sealed class TeamMembershipScopeChangedEventHandler
    : IDomainEventHandler<TeamMembershipScopeChangedEvent>
{
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="TeamMembershipScopeChangedEventHandler"/>.
    /// </summary>
    public TeamMembershipScopeChangedEventHandler(
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _scopeCacheStamp = scopeCacheStamp;
        _navCacheStampService = navCacheStampService;
    }

    /// <inheritdoc />
    public async Task Handle(
        DomainEventNotification<TeamMembershipScopeChangedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        if (
            _scopeCacheStamp is not null
            && @event.AdminId != Guid.Empty
            && @event.TenantId != Guid.Empty
        )
        {
            await _scopeCacheStamp.BumpAsync(@event.AdminId, @event.TenantId, ct);
        }

        if (_navCacheStampService is not null && @event.AdminId != Guid.Empty)
        {
            await _navCacheStampService.BumpUserAsync(@event.AdminId, ct);
        }
    }
}
