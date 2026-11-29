namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request payload for <c>POST /api/v1/auth/admin/force-change-password</c>
/// allowing an admin authenticated with <c>MustChangePassword = true</c> (<c>mcp=true</c>)
/// to set a new password without submitting the temporary initial password again.
/// </summary>
/// <param name="NewPassword">Replacement password complying with tenant/platform policy.</param>
/// <param name="ConfirmPassword">Confirmation matching <paramref name="NewPassword"/>.</param>
/// <param name="RefreshToken">Optional refresh token injected from httpOnly cookie or client body for in-session rotation.</param>
public sealed record ForceChangePasswordRequest(
    string NewPassword,
    string ConfirmPassword,
    string? RefreshToken = null
);
