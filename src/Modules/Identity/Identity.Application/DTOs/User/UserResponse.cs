using Core.Application.Authorization;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for user details (GET)
/// </summary>
/// <param name="Id">Encrypted identifier.</param>
/// <param name="Username">Unique operator username.</param>
/// <param name="FirstName">Operator first name.</param>
/// <param name="LastName">Operator last name.</param>
/// <param name="PhoneNumber">Operator phone number.</param>
/// <param name="Email">Operator email address.</param>
/// <param name="ProfileImageUrl">Profile avatar image URL.</param>
/// <param name="IsActive">True if the operator account is active.</param>
/// <param name="LastLoginAt">UTC timestamp of the last successful login.</param>
/// <param name="CreatedAt">UTC timestamp when the account was created.</param>
/// <param name="ModifiedAt">UTC timestamp when the account was last modified.</param>
/// <param name="Notes">Optional operational notes.</param>
/// <param name="Roles">Roles currently assigned to the operator.</param>
/// <param name="Permissions">Flattened list of all effective permission codes (e.g., "users.create", "reports.print"). This is the union of all permissions from all active roles assigned to this user.</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform operators.</param>
/// <param name="TenantName">Display name of the operator's tenant.</param>
/// <param name="IsSuperUser">True if the operator holds platform-wide super-user privileges.</param>
/// <param name="IsProtected">True if the operator is a protected system account.</param>
/// <param name="IsAccountActivated">True if the operator has completed initial account setup.</param>
/// <param name="MustChangePassword">True if the operator must change password on next login.</param>
/// <param name="IsTwoFactorEnabled">True if two-factor authentication is enabled.</param>
/// <param name="BackupCodesRemaining">Count of unused two-factor recovery backup codes.</param>
/// <param name="IsPasswordExpired">True if the current password has exceeded the tenant expiration policy.</param>
/// <param name="DaysUntilPasswordExpiry">Number of days remaining before the current password expires.</param>
/// <param name="PasswordLastChanged">UTC timestamp of the last password change.</param>
/// <param name="RestrictedFields">Restricted fields per resource for the current user's role(s). Key = resource name (e.g. "users"), Value = list of restricted field names. Used by the frontend to hide columns in CRUD views.</param>
/// <param name="StaffCode">Optional internal staff code identifier.</param>
/// <param name="Bio">Optional biographical profile summary.</param>
/// <param name="ClubAffiliation">Optional affiliated club or organization name.</param>
/// <param name="ActiveBranchName">Optional currently active branch display name.</param>
/// <param name="EditionName">Display name of the tenant's active subscription edition.</param>
/// <param name="IsAvailableForOperations">True if the operator is currently marked available for operational assignments.</param>
/// <param name="SecurityScore">Computed account security posture score from 0 to 100.</param>
/// <param name="UserSettingsJson">Serialized personal UI settings JSON for the operator.</param>
public sealed record UserResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? ProfileImageUrl,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes,
    IReadOnlyList<UserRoleResponse> Roles,
    IReadOnlyList<string> Permissions,
    string? TenantId,
    string? TenantName,
    bool IsSuperUser,
    bool IsProtected,
    bool IsAccountActivated,
    bool MustChangePassword,
    bool IsTwoFactorEnabled = false,
    int? BackupCodesRemaining = null,
    bool IsPasswordExpired = false,
    int? DaysUntilPasswordExpiry = null,
    DateTime? PasswordLastChanged = null,
    IReadOnlyDictionary<string, List<string>>? RestrictedFields = null,
    string? StaffCode = null,
    string? Bio = null,
    string? ClubAffiliation = null,
    string? ActiveBranchName = null,
    string? EditionName = null,
    bool IsAvailableForOperations = true,
    int SecurityScore = 85,
    string? UserSettingsJson = null
)
{
    /// <summary>Account family of this profile.</summary>
    public string PrincipalType => AccountPrincipalTypes.User;

    /// <summary>Domain-neutral JSON alias for <see cref="ClubAffiliation"/>.</summary>
    public string? OrganizationAffiliation => ClubAffiliation;
}
