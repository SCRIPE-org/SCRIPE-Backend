using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify 2FA code during login.
/// TenantId enables deterministic tenant-aware admin resolution.
/// </summary>
public sealed record Verify2FACommand(
    string Identifier,
    string Password,
    string TwoFactorCode,
    string? TenantId = null
) : IRequest<Result<Verify2FAResult>>;

/// <summary>
/// Result of 2FA verification during login.
/// </summary>
public sealed record Verify2FAResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile = null,
    /// <summary>When true, admin must change their password before accessing the system.</summary>
    bool MustChangePassword = false,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null
);
