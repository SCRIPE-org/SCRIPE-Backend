using Core.Application.Abstractions;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 1: /account/dossier (Personal B2B Admin Profile &amp; Dynamic Custom Fields).
/// </summary>
/// <param name="AdminId">Unique identifier of the administrator.</param>
/// <param name="Username">Account username.</param>
/// <param name="Email">Primary email address.</param>
/// <param name="IsEmailVerified">Whether the email address has been verified.</param>
/// <param name="FirstName">Administrator first name.</param>
/// <param name="LastName">Administrator last name.</param>
/// <param name="PhoneNumber">Primary phone number.</param>
/// <param name="ProfileImageUrl">Avatar image URL.</param>
/// <param name="StaffCode">Internal staff badge or operational code.</param>
/// <param name="Bio">Administrator biography or role summary.</param>
/// <param name="ClubAffiliation">Organization or club affiliation name.</param>
/// <param name="ActiveBranchName">Currently selected operational branch name.</param>
/// <param name="IsAvailableForOperations">Whether the administrator is available for active duty.</param>
/// <param name="OperatingTimezone">Preferred operating timezone.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the account was created.</param>
/// <param name="LastLoginAtUtc">UTC timestamp of the last recorded login.</param>
/// <param name="ClubMemberships">Tenant and club memberships associated with the account.</param>
/// <param name="CustomFields">Dynamic custom field metadata and persisted values.</param>
/// <param name="RowVersion">Optimistic concurrency token for the underlying administrator record.</param>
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
    IReadOnlyList<SetupCustomFieldDto> CustomFields,
    byte[]? RowVersion = null,
    AccountPrincipalContextDto? PrincipalContext = null
)
{
    /// <summary>Domain-neutral JSON alias for <see cref="ClubAffiliation"/>.</summary>
    public string? OrganizationAffiliation => ClubAffiliation;

    /// <summary>Domain-neutral JSON alias for <see cref="ClubMemberships"/>.</summary>
    public IReadOnlyList<AccountClubMembershipDto> OrganizationMemberships => ClubMemberships;
}
