namespace Identity.Application.Mapping;

/// <summary>
/// Flat User list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Sensitive credential-lifecycle flags are excluded from generated mappings per AFM001 sensitive-member rules.
/// </summary>
public sealed class UserListMapModel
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
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets the user email address.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets the profile image URL.</summary>
    public string? ProfileImageUrl { get; set; }

    /// <summary>Gets or sets whether the user account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last login.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string? TenantId { get; set; }

    /// <summary>Gets or sets the tenant display name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the user is a platform super user.</summary>
    public bool IsSuperUser { get; set; }

    /// <summary>Gets or sets English names of active roles.</summary>
    public IReadOnlyList<string> RoleNamesEn { get; set; } = [];

    /// <summary>Gets or sets Arabic names of active roles.</summary>
    public IReadOnlyList<string> RoleNamesAr { get; set; } = [];

    /// <summary>Gets or sets English names of assigned user groups.</summary>
    public IReadOnlyList<string> GroupNamesEn { get; set; } = [];

    /// <summary>Gets or sets Arabic names of assigned user groups.</summary>
    public IReadOnlyList<string> GroupNamesAr { get; set; } = [];

    /// <summary>Gets or sets internal notes for the user.</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets whether the caller may modify the user.</summary>
    public bool CanModify { get; set; } = true;

    /// <summary>Gets or sets whether account activation has been completed.</summary>
    public bool IsAccountActivated { get; set; } = true;

    /// <summary>Gets or sets whether the user is a protected guardian account.</summary>
    public bool IsProtected { get; set; }
}
