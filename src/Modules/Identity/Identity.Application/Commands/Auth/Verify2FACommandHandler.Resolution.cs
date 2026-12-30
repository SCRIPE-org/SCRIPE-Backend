using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Account resolution (password vs passwordless pending-ticket) and TOTP / backup-code verification
/// for <see cref="Verify2FACommandHandler"/>.
/// </summary>
public sealed partial class Verify2FACommandHandler
{
    private readonly record struct ResolvedUserResult(
        DomainUser? User,
        TwoFactorPendingTicket? Ticket,
        bool IsPendingPath,
        Error? Failure
    );

    private async Task<ResolvedUserResult> ResolveUserForVerificationAsync(
        Verify2FACommand request,
        CancellationToken ct
    )
    {
        var pendingToken = request.TwoFactorPendingToken;
        if (string.IsNullOrWhiteSpace(pendingToken))
        {
            Guid? requestedTenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TenantId))
            {
                requestedTenantId = _idEncryption.TryDecrypt(request.TenantId);
                if (!requestedTenantId.HasValue)
                {
                    return new ResolvedUserResult(
                        null,
                        null,
                        false,
                        Error.Validation(
                            ErrorCodes.InvalidId,
                            _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                        )
                    );
                }

                if (requestedTenantId == Guid.Empty)
                    requestedTenantId = null;
            }

            // Same isolation as login handler: root domain → system users only, subdomain → tenant users only.
            var byIdentifier = await _userRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                requestedTenantId,
                ct
            );
            return new ResolvedUserResult(byIdentifier, null, IsPendingPath: false, null);
        }

        // Passwordless path (SSO / SAML / magic link / phone OTP): the account comes ONLY from the server-side
        // ticket — never from the client-supplied identifier — and a password must not be mixed in.
        if (!string.IsNullOrEmpty(request.Password))
        {
            return new ResolvedUserResult(
                null,
                null,
                true,
                Error.Validation(ErrorCodes.ValidationFailed, _l["twoFactor.pendingTokenExclusive"])
            );
        }

        var ticket = await _pendingTickets.PeekAsync(pendingToken, ct);
        if (ticket is null || ticket.CustomerAccountId is not null || ticket.UserId == Guid.Empty)
        {
            return new ResolvedUserResult(
                null,
                null,
                true,
                Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.sessionExpired"])
            );
        }

        var user = await _userRepository.GetByIdTrackedWithTenantAsync(ticket.UserId, ct);
        if (
            user is not null
            && !string.IsNullOrWhiteSpace(request.Identifier)
            && !string.Equals(
                request.Identifier,
                user.Username,
                StringComparison.OrdinalIgnoreCase
            )
            && !string.Equals(request.Identifier, user.Email, StringComparison.OrdinalIgnoreCase)
        )
        {
            // A ticket can only ever finish the account it was issued for.
            return new ResolvedUserResult(
                null,
                null,
                true,
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        return new ResolvedUserResult(user, ticket, IsPendingPath: true, null);
    }

    private async Task<Error?> ValidateUserEligibilityAsync(DomainUser user, CancellationToken ct)
    {
        if (user.Tenant is { IsSuspended: true })
        {
            var locKey =
                user.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                $"Tenant is {user.Tenant.SuspensionType} (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (
            user.TenantId.HasValue
            && user.Tenant is not null
            && (!user.Tenant.IsActive || user.Tenant.IsDeleted)
        )
        {
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                "Tenant is deactivated or deleted (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (!user.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                "Account deactivated (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!user.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                "Account not activated (2FA)",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountNotActivated,
                _l["auth.accountNotActivated"]
            );
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                $"Account locked until {user.LockoutEnd:g} (2FA)",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, user.LockoutEnd)
            );
        }

        return null;
    }

    private async Task<Error?> VerifyTotpOrBackupCodeAsync(
        DomainUser user,
        string code,
        string? pendingToken,
        CancellationToken ct
    )
    {
        if (!user.IsTwoFactorEnabled || string.IsNullOrEmpty(user.TwoFactorSecret))
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);

        var totpStatus = await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
            user,
            code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            await _auditService.LogLoginAttemptAsync(
                user.Username,
                false,
                true,
                "2FA TOTP replay rejected",
                ct
            );
            return Error.Validation(
                ErrorCodes.TwoFactorCodeAlreadyUsed,
                _l["twoFactor.codeAlreadyUsed"]
            );
        }

        if (
            totpStatus != TotpVerificationStatus.Valid
            && !user.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
        )
        {
            await RecordFailed2FAAttemptAsync(user, "Invalid 2FA verification code", ct);
            if (!string.IsNullOrWhiteSpace(pendingToken))
                await _pendingTickets.RecordFailureAsync(pendingToken, ct);

            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        return null;
    }
}
