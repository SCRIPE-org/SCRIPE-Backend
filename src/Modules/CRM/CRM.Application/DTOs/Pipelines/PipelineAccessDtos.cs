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
    string RowVersion,
    string? PrincipalSubtitle = null
);
