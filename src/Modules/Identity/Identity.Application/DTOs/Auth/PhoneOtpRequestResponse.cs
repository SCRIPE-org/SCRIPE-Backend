namespace Identity.Application.DTOs.Auth;

/// <summary>Response for phone OTP request (enumeration-safe uniform envelope).</summary>
/// <param name="Sent">Always true (enumeration-safe).</param>
/// <param name="MaskedPhone">Always null for anti-enumeration (never reveals whether a phone is registered).</param>
/// <param name="RetryAfterSeconds">Fixed client-side resend hint in seconds.</param>
/// <param name="Error">Always null for anti-enumeration.</param>
public sealed record PhoneOtpRequestResponse(
    bool Sent,
    string? MaskedPhone,
    int? RetryAfterSeconds,
    string? Error
);
