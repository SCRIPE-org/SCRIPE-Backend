namespace CRM.Application.DTOs.Grants;

/// <summary>
/// Wire DTO representing a CRM Manager Access Grant.
/// </summary>
public sealed record CrmManagerGrantDto(
    string Id,
    string ManagerUserId,
    string? ManagerDisplayName,
    string ScopeKind,
    string? TargetTeamId,
    string? TargetOwnerUserId,
    string? TargetEntityType,
    string? TargetEntityId,
    string GrantedByUserId,
    DateTime GrantedAtUtc,
    DateTime? ExpiresAtUtc,
    DateTime? RevokedAtUtc,
    bool IsActive
);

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
