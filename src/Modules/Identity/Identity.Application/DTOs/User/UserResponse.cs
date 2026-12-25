using Core.Application.Authorization;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for admin details (GET)
/// </summary>
/// <param name="Id">Encrypted identifier.</param>
/// <param name="Username">Unique administrator username.</param>
/// <param name="FirstName">Administrator first name.</param>
/// <param name="LastName">Administrator last name.</param>
/// <param name="PhoneNumber">Administrator phone number.</param>
/// <param name="Email">Administrator email address.</param>
/// <param name="ProfileImageUrl">Profile avatar image URL.</param>
/// <param name="IsActive">True if the administrator account is active.</param>
/// <param name="LastLoginAt">UTC timestamp of the last successful login.</param>
/// <param name="CreatedAt">UTC timestamp when the account was created.</param>
/// <param name="ModifiedAt">UTC timestamp when the account was last modified.</param>
/// <param name="Notes">Optional administrative notes.</param>
/// <param name="Roles">Roles currently assigned to the administrator.</param>
/// <param name="Permissions">Flattened list of all effective permission codes (e.g., "users.create", "reports.print"). This is the union of all permissions from all active roles assigned to this admin.</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform administrators.</param>
/// <param name="TenantName">Display name of the administrator's tenant.</param>
/// <param name="IsSuperAdmin">True if the administrator holds platform-wide super-admin privileges.</param>
/// <param name="IsProtected">True if the administrator is a protected system account.</param>
/// <param name="IsAccountActivated">True if the administrator has completed initial account setup.</param>
/// <param name="MustChangePassword">True if the administrator must change password on next login.</param>
/// <param name="IsTwoFactorEnabled">True if two-factor authentication is enabled.</param>
/// <param name="BackupCodesRemaining">Count of unused two-factor recovery backup codes.</param>
/// <param name="IsPasswordExpired">True if the current password has exceeded the tenant expiration policy.</param>
/// <param name="DaysUntilPasswordExpiry">Number of days remaining before the current password expires.</param>
/// <param name="PasswordLastChanged">UTC timestamp of the last password change.</param>
/// <param name="RestrictedFields">Restricted fields per resource for the current user's role(s). Key = resource name (e.g. "admins"), Value = list of restricted field names. Used by the frontend to hide columns in CRUD views.</param>
/// <param name="StaffCode">Optional internal staff code identifier.</param>
/// <param name="Bio">Optional biographical profile summary.</param>
/// <param name="ClubAffiliation">Optional affiliated club or organization name.</param>
/// <param name="ActiveBranchName">Optional currently active branch display name.</param>
/// <param name="EditionName">Display name of the tenant's active subscription edition.</param>
/// <param name="IsAvailableForOperations">True if the administrator is currently marked available for operational assignments.</param>
/// <param name="SecurityScore">Computed account security posture score from 0 to 100.</param>
/// <param name="AdminSettingsJson">Serialized personal UI settings JSON for the administrator.</param>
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
    bool IsSuperAdmin,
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
    string? AdminSettingsJson = null
)
{
    /// <summary>Account family of this profile.</summary>
    public string PrincipalType => AccountPrincipalTypes.User;

    /// <summary>Domain-neutral JSON alias for <see cref="ClubAffiliation"/>.</summary>
    public string? OrganizationAffiliation => ClubAffiliation;
}
