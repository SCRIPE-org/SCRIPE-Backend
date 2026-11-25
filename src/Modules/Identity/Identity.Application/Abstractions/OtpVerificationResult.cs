namespace Identity.Application.Abstractions;

/// <summary>
/// Result of OTP verification.
/// </summary>
public sealed record OtpVerificationResult(
    bool IsValid,
    string? ErrorMessage = null,
    int RemainingAttempts = 0,
    Guid? OtpId = null
);
