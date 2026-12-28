using AstraFlow.Security;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for customer account list items with AstraFlow FLS redaction governance.
/// </summary>
public sealed class CustomerAccountListMapDto
{
    /// <summary>Gets or sets the encrypted customer account identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the customer's last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the customer account's email address.</summary>
    [AstraSensitive]
    public string? Email { get; set; }

    /// <summary>Gets or sets whether the customer account is active.</summary>
    public bool IsActive { get; set; }
}
