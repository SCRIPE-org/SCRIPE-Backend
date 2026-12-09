namespace CRM.Application.DTOs.Grants;

/// <summary>
/// Request DTO for creating a CRM Manager Access Grant.
/// </summary>
public sealed record CreateCrmManagerGrantRequestDto(
    string ManagerUserId,
    string ScopeKind,
    string? TargetTeamId = null,
    string? TargetOwnerUserId = null,
    string? TargetEntityType = null,
    string? TargetEntityId = null,
    DateTime? ExpiresAtUtc = null
);
