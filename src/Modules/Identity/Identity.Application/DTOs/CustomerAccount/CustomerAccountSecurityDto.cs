using AstraFlow.Security;

namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Customer account security governance DTO explicitly demonstrating AstraFlow.Security integration.
/// Contains credentials and authentication secrets decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class CustomerAccountSecurityDto
{
    /// <summary>Gets or sets the unique username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the salted password hash (protected by field-level security).</summary>
    [AstraSensitive]
    public string? PasswordHash { get; set; }

    /// <summary>Gets or sets the encrypted TOTP two-factor secret (protected by field-level security).</summary>
    [AstraSensitive]
    public string? TwoFactorSecret { get; set; }

    /// <summary>Gets or sets the security stamp used for token invalidation.</summary>
    [AstraSensitive]
    public string? SecurityStamp { get; set; }
}
