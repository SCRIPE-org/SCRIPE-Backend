using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// DTO for login request
/// </summary>
public sealed record LoginRequest(
    [Required] string Username,
    [Required] string Password,
    string? DeviceInfo
);

/// <summary>
/// DTO for admin login request
/// </summary>
public sealed record AdminLoginRequest(
    [Required] string Username,
    [Required] string Password,
    string? DeviceInfo
);

/// <summary>
/// DTO for registration request
/// </summary>
public sealed record RegisterRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [Required] [property: Compare("Password")] string ConfirmPassword,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber
);

/// <summary>
/// DTO for token response
/// </summary>
public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    string TokenType = "Bearer"
);

/// <summary>
/// DTO for refresh token request
/// </summary>
public sealed record RefreshTokenRequest([Required] string RefreshToken);

/// <summary>
/// DTO for change password request
/// </summary>
public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required] [MinLength(6)] string NewPassword,
    [Required] [property: Compare("NewPassword")] string ConfirmPassword
);

/// <summary>
/// DTO for reset password request (with code)
/// </summary>
public sealed record ResetPasswordRequest(
    [Required] string Email,
    [Required] string Code,
    [Required] [MinLength(6)] string NewPassword,
    [Required] [property: Compare("NewPassword")] string ConfirmPassword
);

/// <summary>
/// DTO for forgot password request
/// </summary>
public sealed record ForgotPasswordRequest([Required] [EmailAddress] string Email);

/// <summary>
/// DTO for verify email/phone request
/// </summary>
public sealed record VerifyCodeRequest([Required] string Code);

/// <summary>
/// DTO for external login request
/// </summary>
public sealed record ExternalLoginRequest(
    [Required] string Provider, // "google", "facebook", "apple"
    [Required] string Token,
    string? DeviceInfo
);

/// <summary>
/// DTO for current user response
/// </summary>
public sealed record CurrentUserResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    bool IsAdmin,
    string? TenantId,
    string? TenantName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions
);
