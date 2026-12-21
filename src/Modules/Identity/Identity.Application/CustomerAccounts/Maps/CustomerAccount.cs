namespace Identity.Application.CustomerAccounts.Maps;

/// <summary>
/// Flat CustomerAccount model designed for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Directly inherits from System.Object (no base class) per AFM001 source generator invariants.
/// </summary>
public class CustomerAccount
{
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? MiddleName { get; set; }
    public string? Email { get; set; }
    public bool IsEmailVerified { get; set; }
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
