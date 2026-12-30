using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when a user switches their active tenant drill-down context.
/// </summary>
/// <param name="UserId">The identifier of the user switching tenant context.</param>
/// <param name="PreviousTenantId">The previously active tenant identifier, if any.</param>
/// <param name="NewTenantId">The newly selected tenant identifier, if any.</param>
public sealed record TenantContextSwitchedEvent(
    Guid UserId,
    Guid? PreviousTenantId,
    Guid? NewTenantId
) : DomainEvent;
