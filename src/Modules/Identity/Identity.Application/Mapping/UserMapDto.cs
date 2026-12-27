using AstraFlow.Mapper;
using AstraFlow.Security;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="User"/> detail records.
/// </summary>
public sealed class UserMapDto
{
    /// <summary>Gets or sets the encrypted user identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the operational username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the user first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the user last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the user phone number.</summary>
    [AstraSensitive]
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets the user email address.</summary>
    [AstraSensitive]
    public string? Email { get; set; }

    /// <summary>Gets or sets the profile image URL.</summary>
    public string? ProfileImageUrl { get; set; }

    /// <summary>Gets or sets whether the user account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last login.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityNullableDateTime))]
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last modification.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets internal notes for the user.</summary>
    [AstraSensitive]
    public string? Notes { get; set; }

    /// <summary>Gets or sets assigned roles.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityRoles))]
    public IReadOnlyList<UserRoleResponse> Roles { get; set; } = [];

    /// <summary>Gets or sets resolved permission codes.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityStrings))]
    public IReadOnlyList<string> Permissions { get; set; } = [];

    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string? TenantId { get; set; }

    /// <summary>Gets or sets the tenant display name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the user is a platform super user.</summary>
    public bool IsSuperUser { get; set; }

    /// <summary>Gets or sets whether the user is a protected guardian account.</summary>
    public bool IsProtected { get; set; }

    /// <summary>Gets or sets whether account activation has been completed.</summary>
    public bool IsAccountActivated { get; set; }

    /// <summary>Gets or sets whether two-factor authentication is enabled.</summary>
    public bool IsTwoFactorEnabled { get; set; }

    /// <summary>Gets or sets the number of remaining 2FA backup codes.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityNullableInt))]
    public int? BackupCodesRemaining { get; set; }

    /// <summary>Gets or sets restricted field metadata per resource.</summary>
    [AstraValueConverter(typeof(UserMaps), nameof(UserMaps.IdentityRestrictedFields))]
    public IReadOnlyDictionary<string, List<string>>? RestrictedFields { get; set; }

    /// <summary>Gets or sets the operational staff code.</summary>
    public string? StaffCode { get; set; }

    /// <summary>Gets or sets the user biography.</summary>
    [AstraSensitive]
    public string? Bio { get; set; }

    /// <summary>Gets or sets the club affiliation display label.</summary>
    public string? ClubAffiliation { get; set; }

    /// <summary>Gets or sets the active branch display name.</summary>
    public string? ActiveBranchName { get; set; }

    /// <summary>Gets or sets the current edition display name.</summary>
    public string? EditionName { get; set; }

    /// <summary>Gets or sets whether the user is available for operations.</summary>
    public bool IsAvailableForOperations { get; set; }

    /// <summary>Gets or sets the computed security posture score.</summary>
    public int SecurityScore { get; set; }

    /// <summary>Gets or sets serialized operator settings JSON.</summary>
    public string? UserSettingsJson { get; set; }
}
