namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /phone-otp/verify</summary>
public sealed record VerifyPhoneOtpLoginRequest(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo
);
