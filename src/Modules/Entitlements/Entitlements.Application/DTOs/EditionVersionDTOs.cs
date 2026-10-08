
using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for edition version details.</summary>
/// <summary>
/// Represents the EditionVersionResponse type.
/// </summary>
public sealed record EditionVersionResponse(
    string Id,
    string EditionId,
    int VersionNumber,
    string? ChangeNotes,
    string RolloutStrategy,
    string Status,
    DateTime? ScheduledAt,
    int? CanaryPercentage,
    DateTime? CompletedAt,
    DateTime? CanceledAt,
    string? PublishedBy,
    DateTime CreatedAt
);

/// <summary>Response DTO for edition version list items.</summary>
/// <summary>
/// Represents the EditionVersionListResponse type.
/// </summary>
public sealed record EditionVersionListResponse(
    string Id,
    int VersionNumber,
    string? ChangeNotes,
    string RolloutStrategy,
    string Status,
    DateTime? ScheduledAt,
    DateTime? CompletedAt,
    int? CanaryPercentage,
    string? PricingSnapshotJson,
    DateTime CreatedAt
);
