using System.ComponentModel.DataAnnotations;

namespace Identity.Infrastructure.Settings;

/// <summary>
/// OTP verification configuration settings.
/// </summary>
public sealed class VerificationSettings
{
    /// <summary>
    /// Configuration section name for OTP verification settings.
    /// </summary>
    public const string SectionName = "Verification";

    /// <summary>
    /// Dedicated key used to protect short OTPs before persistence. Configure this through
    /// Verification__VerifierKey in every production environment; do not reuse Jwt:Secret.
    /// </summary>
    public string VerifierKey { get; set; } = string.Empty;

    /// <summary>
    /// OTP code length (default 6 digits; strictly 6 to 10 digits).
    /// </summary>
    [Range(6, 10)]
    public int CodeLength { get; set; } = 6;

    /// <summary>
    /// OTP expiration in minutes for signup / email verification flows.
    /// </summary>
    [Range(1, 60)]
    public int ExpirationMinutes { get; set; } = 10;

    /// <summary>
    /// OTP expiration in minutes for password reset flows.
    /// </summary>
    [Range(1, 120)]
    public int PasswordResetExpirationMinutes { get; set; } = 10;

    /// <summary>
    /// Maximum resend attempts before cooldown.
    /// </summary>
    [Range(1, 10)]
    public int MaxResendAttempts { get; set; } = 3;

    /// <summary>
    /// Cooldown period in minutes after max resend attempts.
    /// </summary>
    [Range(1, 1440)]
    public int ResendCooldownMinutes { get; set; } = 30;

    /// <summary>
    /// Maximum verification attempts per OTP.
    /// </summary>
    [Range(1, 10)]
    public int MaxVerificationAttempts { get; set; } = 5;

    /// <summary>
    /// Time window in minutes for counting resend attempts.
    /// </summary>
    [Range(1, 1440)]
    public int ResendWindowMinutes { get; set; } = 60;
}
