using AstraFlow.Security;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Flat User DTO designed for zero-allocation compile-time mapping via [AstraGenerateMapping].
/// Adheres strictly to AstraFlow 2.3.0 Roslyn source generator requirements:
/// public parameterless constructor, public { get; set; } properties, identical supported scalar types,
/// and strictly omits all sensitive security members (AFM001 compliance).
/// PII fields are decorated with [AstraSensitive] for AstraFlow.Security governance.
/// </summary>
public class UserDto
{
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? MiddleName { get; set; }

    [AstraSensitive]
    public string? Email { get; set; }
    public bool IsEmailVerified { get; set; }

    [AstraSensitive]
    public string? PhoneNumber { get; set; }
    public bool IsPhoneVerified { get; set; }
    public string? Country { get; set; }
    public string? Government { get; set; }
    public string? City { get; set; }
    public int Providers { get; set; }
    public int FailedLoginAttempts { get; set; }
    public bool IsTwoFactorEnabled { get; set; }
    public bool IsProcessingRestricted { get; set; }
}
