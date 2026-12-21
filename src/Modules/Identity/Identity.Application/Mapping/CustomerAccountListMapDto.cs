using AstraFlow.Security;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for User list items with AstraFlow FLS redaction governance.
/// </summary>
public sealed class CustomerAccountListMapDto
{
    /// <summary>Gets or sets the encrypted user identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the user's first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the user's last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the user's email address.</summary>
    [AstraSensitive]
    public string? Email { get; set; }

    /// <summary>Gets or sets whether the user account is active.</summary>
    public bool IsActive { get; set; }
}
