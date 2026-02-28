using Core.Domain.Abstractions;

namespace Core.Domain.Events;

/// <summary>
/// Domain event published when a tenant's subscription expires (trial or regular),
/// signaling the system to gracefully suspend the tenant or fall back to a free plan.
/// </summary>
public sealed record SubscriptionExpiredEvent(
    Guid TenantId,
    Guid? EditionId,
    string? EditionName,
    DateTime ExpiredAt,
    string? Reason = null
) : DomainEvent;
