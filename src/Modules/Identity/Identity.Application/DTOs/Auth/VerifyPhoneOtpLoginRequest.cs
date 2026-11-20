namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /phone-otp/verify</summary>
/// <param name="Identifier">Email, username, or phone number.</param>
/// <param name="Code">6-digit SMS verification code.</param>
/// <param name="TenantId">Optional encrypted tenant identifier; omit for platform/multi-workspace discovery.</param>
/// <param name="DeviceInfo">Optional client device metadata.</param>
/// <param name="StaySignedIn">When true, requests a persistent 7-day refresh cookie (default false = 24 h).</param>
/// <param name="IsPlatformAdmin">When true (and <paramref name="TenantId"/> is empty), selects the platform workspace from a multi-workspace picker.</param>
public sealed record VerifyPhoneOtpLoginRequest(
    string Identifier,
    string Code,
    string? TenantId = null,
    string? DeviceInfo = null,
    bool StaySignedIn = false,
    bool IsPlatformAdmin = false
);
