using AstraFlow.Security;

namespace Identity.Application.DTOs.User;

/// <summary>
/// User security governance DTO explicitly demonstrating AstraFlow.Security integration.
/// Contains credentials and authentication secrets decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class UserSecurityDto
{
    public string Username { get; set; } = string.Empty;

    [AstraSensitive]
    public string? PasswordHash { get; set; }

    [AstraSensitive]
    public string? TwoFactorSecret { get; set; }

    [AstraSensitive]
    public string? SecurityStamp { get; set; }
}
