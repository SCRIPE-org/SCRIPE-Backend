using Core.Application.Messaging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify 2FA code during login.
/// </summary>
public sealed record Verify2FACommand(
    string Username,
    string Password,
    string TwoFactorCode
) : ICommand<Verify2FAResult>;

/// <summary>
/// Result of 2FA verification during login.
/// </summary>
public sealed record Verify2FAResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt
);
