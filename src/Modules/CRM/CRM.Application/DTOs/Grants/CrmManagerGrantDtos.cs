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
