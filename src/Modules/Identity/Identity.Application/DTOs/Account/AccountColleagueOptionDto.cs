namespace Identity.Application.DTOs.Account;

/// <summary>
/// Represents an administrator colleague within the caller's strict tenancy boundary
/// eligible for authority delegation lookups.
/// </summary>
public sealed record AccountColleagueOptionDto(
    string AdminId,
    string FullName,
    string Email,
    string Username,
    string RoleLabel,
    bool IsSuperAdmin
);
