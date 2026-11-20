namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /phone-otp/request</summary>
/// <param name="Identifier">Email, username, or registered phone number.</param>
/// <param name="TenantId">Optional encrypted tenant identifier; empty/null means platform or multi-workspace discovery.</param>
public sealed record RequestPhoneOtpLoginRequest(string Identifier, string? TenantId = null);
