namespace Core.Application.DTOs;

/// <summary>
/// Redacted lifecycle audit entry returned by <c>GET /api/v1/webhooks/{id}/audit</c>.
/// Strictly omits raw old/new values, secrets, emails, user agents, and user IDs.
/// </summary>
public sealed record WebhookAuditEventDto(
    string Id,
    string Action,
    string ActorName,
    string ActorInitials,
    string Summary,
    DateTime OccurredAt,
    string? Details
);
