using Core.Application.Abstractions;
using Identity.Application.Abstractions;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Multi-Tenant / Branch membership item for an Enterprise Administrator.
/// </summary>
public sealed record AccountClubMembershipDto(
    string MembershipId,
    string TenantId,
    string TenantName,
    string? TenantSlug,
    string? EditionName,
    string RoleTitle,
    bool IsPrimary,
    DateTime JoinedAtUtc
);

/// <summary>
/// Response DTO for Page 1: /account/dossier (Personal B2B Admin Profile & Dynamic Custom Fields).
/// </summary>
public sealed record AccountDossierDto(
    string AdminId,
    string Username,
    string Email,
    bool IsEmailVerified,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? ProfileImageUrl,
    string? StaffCode,
    string? Bio,
    string? ClubAffiliation,
    string? ActiveBranchName,
    bool IsAvailableForOperations,
    string OperatingTimezone,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc,
    IReadOnlyList<AccountClubMembershipDto> ClubMemberships,
    IReadOnlyList<SetupCustomFieldDto> CustomFields
);
