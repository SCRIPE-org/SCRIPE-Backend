using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Partial implementation of <see cref="VerifyMagicLinkLoginCommandHandler"/>.
/// </summary>
public sealed partial class VerifyMagicLinkLoginCommandHandler
{
    /// <summary>Source tag stored in the 2FA pending ticket for magic-link logins.</summary>
    public const string TwoFactorSource = "magic-link";

    // ── Tenant-scoped (or explicit platform) verify ──────────────────────────────
    private async Task<Result<TokenResponse>> VerifyForSingleTenantAsync(
        string tokenHash,
        Guid? tenantId,
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        // Load ALL users sharing this hash so we can locate the user for the requested
        // tenant (prevents wrong-user return when the lookup returns an arbitrary first match).
        // The token is then consumed on every workspace atomically in AuthenticateUserAsync —
        // one redemption ends the magic link for all workspaces, preventing cross-workspace replay.
        var allUsers = await _userRepository.GetAllByMagicLinkTokenHashAsync(tokenHash, ct);

        if (allUsers.Count == 0)
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );

        var user = allUsers.FirstOrDefault(a => a.TenantId == tenantId);

        if (
            user is null
            || user.MagicLinkTokenExpiry is null
            || user.MagicLinkTokenExpiry < DateTime.UtcNow
        )
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );
        }

        return await AuthenticateUserAsync(user, tokenHash, request, ct);
    }

    // ── Shared authentication logic ───────────────────────────────────────────────
    private async Task<Result<TokenResponse>> AuthenticateUserAsync(
        DomainUser user,
        string tokenHash,
        VerifyMagicLinkLoginCommand request,
        CancellationToken ct
    )
    {
        // Account-health gates — identical to password login. They run BEFORE the token is
        // consumed so a transient condition (lockout) does not burn the owner's link.
        if (!user.IsActive || !user.IsAccountActivated)
        {
            await TryLogMagicLinkAttemptAsync(user.Username, false, "Account deactivated");
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (user.Tenant is { IsActive: false })
        {
            await TryLogMagicLinkAttemptAsync(user.Username, false, "Tenant deactivated");
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (user.Tenant?.IsSuspended == true)
        {
            await TryLogMagicLinkAttemptAsync(user.Username, false, "Tenant suspended");
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"]);
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            await TryLogMagicLinkAttemptAsync(user.Username, false, "Account locked");
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        // Single-use, atomic: ONE conditional UPDATE clears the hash on ALL records sharing it.
        // If it affects no rows the link was already redeemed (replay / concurrent redemption)
        // or expired in the meantime — no session may be minted.
        var consumed = await _userRepository.TryConsumeMagicLinkTokenAsync(tokenHash, ct);
        if (consumed == 0)
        {
            await TryLogMagicLinkAttemptAsync(
                user.Username,
                false,
                "Magic link invalid or already consumed"
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidToken,
                _l["auth.magicLink.invalidOrExpired"]
            );
        }

        // SF-2: a magic link proves inbox access only. Users that must pass a second factor are
        // parked behind a single-use pending ticket (redeemed via Verify2FACommand, no password);
        // everyone else gets the standard session (7 d / 24 h refresh lifetime, last-login stamp).
        var issued = await _sessionIssuer.IssueAsync(
            user,
            TwoFactorSource,
            request.StaySignedIn,
            request.DeviceInfo,
            request.IpAddress,
            ct
        );
        if (issued.IsSuccess && !issued.Value.Requires2FA)
        {
            await TryLogMagicLinkAttemptAsync(user.Username, true, "Magic link login");
        }

        return issued;
    }

    private async Task TryLogMagicLinkAttemptAsync(string identifier, bool success, string reason)
    {
        if (_auditService is null)
            return;
        try
        {
            await _auditService.LogLoginAttemptAsync(
                identifier,
                success,
                true,
                reason,
                CancellationToken.None
            );
        }
        catch { }
    }
}
