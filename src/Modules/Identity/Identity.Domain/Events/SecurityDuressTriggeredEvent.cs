using System;
using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Domain event published to the Outbox when an administrator authenticates or triggers a Silent Duress / Panic PIN.
/// Silently alerts Club Security Officers and freezes bulk data exports while presenting a safe restricted decoy view.
/// </summary>
public sealed record SecurityDuressTriggeredEvent(
    Guid AdminId,
    Guid? TenantId,
    string? IpAddress,
    DateTime TriggeredAtUtc
) : DomainEvent;
