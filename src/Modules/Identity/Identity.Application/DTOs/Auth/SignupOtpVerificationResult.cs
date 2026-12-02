namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of email OTP verification during signup.
/// Contains a short-lived signed token that proves email ownership.
/// </summary>
/// <param name="IsValid">True when verification succeeded; otherwise false.</param>
/// <param name="VerificationToken">HMAC-signed token proving email ownership. 15-minute TTL. Must be submitted with the registration request. Null when verification fails.</param>
/// <param name="Error">Error message describing why verification failed, if any.</param>
public sealed record SignupOtpVerificationResult(
    bool IsValid,
    string? VerificationToken,
    string? Error
);
