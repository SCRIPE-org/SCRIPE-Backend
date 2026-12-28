using AstraFlow.Security;

namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Flat customer account DTO designed for zero-allocation compile-time mapping via [AstraGenerateMapping].
/// Adheres strictly to AstraFlow 2.4.7 Roslyn source generator requirements:
/// public parameterless constructor, public { get; set; } properties, identical supported scalar types,
/// and strictly omits all sensitive security members (AFM001 compliance).
/// PII fields are decorated with [AstraSensitive] for AstraFlow.Security governance.
/// </summary>
public class CustomerAccountDto
{
    /// <summary>Gets or sets the unique username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the middle name.</summary>
    public string? MiddleName { get; set; }

    /// <summary>Gets or sets the email address of the customer account or SSO principal.</summary>
    [AstraSensitive]
    public string? Email { get; set; }

    /// <summary>Gets or sets a value indicating whether the email address is verified.</summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>Gets or sets the phone number.</summary>
    [AstraSensitive]
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets a value indicating whether the phone number is verified.</summary>
    public bool IsPhoneVerified { get; set; }

    /// <summary>Gets or sets the country name or ISO code.</summary>
    public string? Country { get; set; }

    /// <summary>Gets or sets the governorate, state, or region.</summary>
    public string? Government { get; set; }

    /// <summary>Gets or sets the city name.</summary>
    public string? City { get; set; }

    /// <summary>Gets or sets the bitmask or count of linked authentication providers.</summary>
    public int Providers { get; set; }

    /// <summary>Gets or sets the count of consecutive failed login attempts.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Gets or sets a value indicating whether two-factor authentication is enabled.</summary>
    public bool IsTwoFactorEnabled { get; set; }

    /// <summary>Gets or sets a value indicating whether personal data processing is restricted under GDPR.</summary>
    public bool IsProcessingRestricted { get; set; }
}
