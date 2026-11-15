namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /phone-otp/request</summary>
public sealed record RequestPhoneOtpLoginRequest(string Identifier, string? TenantId);
