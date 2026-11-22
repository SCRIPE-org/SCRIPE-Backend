namespace Identity.Application.Abstractions;

/// <summary>
/// Result of OTP send check.
/// </summary>
public sealed record OtpSendCheckResult(
    bool CanSend,
    string? Message = null,
    int? RetryAfterSeconds = null,
    int AttemptsRemaining = 0
);
