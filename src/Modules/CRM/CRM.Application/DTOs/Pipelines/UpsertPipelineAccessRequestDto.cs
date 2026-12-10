namespace CRM.Application.DTOs.Pipelines;

/// <summary>
/// Request payload to grant or update a user or team's access level on a CRM pipeline.
/// </summary>
public sealed record UpsertPipelineAccessRequestDto(
    string PrincipalKind,
    string PrincipalId,
    string AccessLevel,
    DateTime? ExpiresAtUtc = null
);
