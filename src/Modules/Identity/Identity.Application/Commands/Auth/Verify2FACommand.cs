using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for verify2 f a command.
/// Contains fields such as Identifier, Password, TwoFactorCode, TenantId.
/// </summary>
public sealed record Verify2FACommand(
    string Identifier,
    string Password,
    string TwoFactorCode,
    string? TenantId = null
) : ICommand<Verify2FAResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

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
