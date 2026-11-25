namespace Identity.Application.Abstractions;

/// <summary>
/// Effective OTP and password recovery challenge limits resolved from verification configuration.
/// </summary>
/// <param name="OtpExpirationMinutes">General OTP challenge validity in minutes.</param>
/// <param name="PasswordResetExpirationMinutes">Password reset OTP and magic-link validity in minutes.</param>
/// <param name="MaxResendAttempts">Maximum challenge sends permitted within <paramref name="ResendWindowMinutes"/>.</param>
/// <param name="ResendCooldownMinutes">Cooldown period in minutes enforced once resend attempts are exhausted.</param>
/// <param name="MaxVerificationAttempts">Maximum failed verification attempts per challenge before lockout.</param>
/// <param name="ResendWindowMinutes">Sliding lookback window in minutes used for resend rate limiting.</param>
public sealed record VerificationPolicyDto(
    int OtpExpirationMinutes,
    int PasswordResetExpirationMinutes,
    int MaxResendAttempts,
    int ResendCooldownMinutes,
    int MaxVerificationAttempts,
    int ResendWindowMinutes
);
