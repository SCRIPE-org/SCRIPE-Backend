namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for authentication tokens
/// </summary>
public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    bool Requires2FA = false
);
