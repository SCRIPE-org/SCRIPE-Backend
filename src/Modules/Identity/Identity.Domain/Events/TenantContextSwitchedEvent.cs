using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an admin switches their active tenant drill-down context.
/// </summary>
/// <param name="AdminId">The identifier of the admin switching tenant context.</param>
/// <param name="PreviousTenantId">The previously active tenant identifier, if any.</param>
/// <param name="NewTenantId">The newly selected tenant identifier, if any.</param>
public sealed record TenantContextSwitchedEvent(
    Guid AdminId,
    Guid? PreviousTenantId,
    Guid? NewTenantId
) : DomainEvent;
