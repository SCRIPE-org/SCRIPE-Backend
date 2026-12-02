namespace Identity.Application.Mapping;

/// <summary>
/// Flat Admin list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Sensitive credential-lifecycle flags are excluded from generated mappings per AFM001 sensitive-member rules.
/// </summary>
public sealed class AdminListMapModel
{
    /// <summary>Gets or sets the encrypted admin identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the admin username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the admin first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the admin last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the admin phone number.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets the admin email address.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets the profile image URL.</summary>
    public string? ProfileImageUrl { get; set; }

    /// <summary>Gets or sets whether the admin account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last login.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string? TenantId { get; set; }

    /// <summary>Gets or sets the tenant display name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the admin is a platform super admin.</summary>
    public bool IsSuperAdmin { get; set; }

    /// <summary>Gets or sets English names of active roles.</summary>
    public IReadOnlyList<string> RoleNamesEn { get; set; } = [];

    /// <summary>Gets or sets Arabic names of active roles.</summary>
    public IReadOnlyList<string> RoleNamesAr { get; set; } = [];

    /// <summary>Gets or sets English names of assigned user groups.</summary>
    public IReadOnlyList<string> GroupNamesEn { get; set; } = [];

    /// <summary>Gets or sets Arabic names of assigned user groups.</summary>
    public IReadOnlyList<string> GroupNamesAr { get; set; } = [];

    /// <summary>Gets or sets internal notes for the admin.</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets whether the caller may modify the admin.</summary>
    public bool CanModify { get; set; } = true;

    /// <summary>Gets or sets whether account activation has been completed.</summary>
    public bool IsAccountActivated { get; set; } = true;

    /// <summary>Gets or sets whether the admin is a protected guardian account.</summary>
    public bool IsProtected { get; set; }
}
