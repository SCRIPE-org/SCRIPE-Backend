using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Authenticated self-service password change request for a customer account.
/// </summary>
/// <param name="CurrentPassword">Caller's current password for re-authentication.</param>
/// <param name="NewPassword">Replacement password complying with tenant security policy.</param>
/// <param name="ConfirmPassword">Optional confirmation password matching <paramref name="NewPassword"/> when provided.</param>
/// <param name="TwoFactorCode">Current TOTP or backup code when two-factor authentication is enabled.</param>
/// <param name="RefreshToken">Optional current refresh token rotated in-place so the active session stays signed in.</param>
public sealed record CustomerAccountChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required] string NewPassword,
    string? ConfirmPassword = null,
    string? TwoFactorCode = null,
    string? RefreshToken = null
);
