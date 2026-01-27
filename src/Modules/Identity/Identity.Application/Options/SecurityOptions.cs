namespace Identity.Application.Options;

/// <summary>
/// Security configuration options for authentication and lockout policies.
/// </summary>
public class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>
    /// Maximum failed login attempts before account lockout.
    /// </summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>
    /// Duration of account lockout in minutes.
    /// </summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>
    /// OTP expiration time in minutes.
    /// </summary>
    public int OtpExpirationMinutes { get; set; } = 5;

    /// <summary>
    /// Session timeout in minutes.
    /// </summary>
    public int SessionTimeoutMinutes { get; set; } = 60;
}
