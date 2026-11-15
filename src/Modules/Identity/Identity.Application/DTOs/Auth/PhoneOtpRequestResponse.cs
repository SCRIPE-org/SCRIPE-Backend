namespace Identity.Application.DTOs.Auth;

/// <summary>Response for phone OTP request (includes masked phone for UX)</summary>
/// <param name="Sent">True if the OTP message was dispatched.</param>
/// <param name="MaskedPhone">Masked phone number: "••••1234"</param>
/// <param name="RetryAfterSeconds">Seconds the caller must wait before requesting another OTP.</param>
/// <param name="Error">Error message describing why verification failed, if any.</param>
public sealed record PhoneOtpRequestResponse(
    bool Sent,
    string? MaskedPhone,
    int? RetryAfterSeconds,
    string? Error
);
