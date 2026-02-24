namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for subscription details.</summary>
public sealed record SubscriptionResponse(
    string Id,
    string TenantId,
    string EditionId,
    string EditionName,
    string Type,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>Response DTO for subscription list items.</summary>
public sealed record SubscriptionListResponse(
    string Id,
    string TenantId,
    string EditionId,
    string EditionName,
    string Type,
    string Status,
    DateTime StartDate,
    DateTime CreatedAt
);
