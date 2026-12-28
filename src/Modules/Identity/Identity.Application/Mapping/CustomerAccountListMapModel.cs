namespace Identity.Application.Mapping;

/// <summary>
/// Flat customer account list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class CustomerAccountListMapModel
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
    public string? Email { get; set; }

    /// <summary>Gets or sets whether the customer account is active.</summary>
    public bool IsActive { get; set; }
}
