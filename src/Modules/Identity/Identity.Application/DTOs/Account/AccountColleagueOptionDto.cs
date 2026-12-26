namespace Identity.Application.DTOs.Account;

/// <summary>
/// Represents an operational user colleague within the caller's strict tenancy boundary
/// eligible for authority delegation lookups.
/// </summary>
public sealed record AccountColleagueOptionDto(
    string UserId,
    string FullName,
    string Email,
    string Username,
    string RoleLabel,
    bool IsSuperAdmin
);
