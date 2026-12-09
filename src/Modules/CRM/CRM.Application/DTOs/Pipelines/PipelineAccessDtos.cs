using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// Pipeline ACL entry DTO returned on wire with encrypted identifiers.
/// </summary>
public sealed record CrmPipelineAccessDto(
    string Id,
    string PipelineId,
    string PrincipalKind,
    string PrincipalId,
    string? PrincipalDisplayName,
    string AccessLevel,
    string GrantedByUserId,
    DateTime GrantedAtUtc,
    DateTime? ExpiresAtUtc,
    string RowVersion
);

/// <summary>
/// Request payload to grant or update a user or team's access level on a CRM pipeline.
/// </summary>
public sealed record UpsertPipelineAccessRequestDto(
    string PrincipalKind,
    string PrincipalId,
    string AccessLevel,
    DateTime? ExpiresAtUtc = null
);
