namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response for OTP send operations.
/// </summary>
public sealed record OtpSendResponse(bool Sent, string? Message, int? RetryAfterSeconds);
