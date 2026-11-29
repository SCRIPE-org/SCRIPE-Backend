namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of POST /signup/complete-session — JWT issuance after successful payment.
/// </summary>
public sealed record SignupCompleteResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    string TenantId,
    string TenantCode,
    string TenantName,
    string RedirectUrl,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    bool RequireMfaEnrollment = false
);
