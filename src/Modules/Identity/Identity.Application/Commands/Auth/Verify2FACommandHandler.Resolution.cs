using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Account resolution (password vs passwordless pending-ticket) and TOTP / backup-code verification
/// for <see cref="Verify2FACommandHandler"/>.
/// </summary>
public sealed partial class Verify2FACommandHandler
{
    private readonly record struct ResolvedAdminResult(
        AdminEntity? Admin,
        TwoFactorPendingTicket? Ticket,
        bool IsPendingPath,
        Error? Failure
    );

    private async Task<ResolvedAdminResult> ResolveAdminForVerificationAsync(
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
                    return new ResolvedAdminResult(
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

            // Same isolation as login handler: root domain → system admins only, subdomain → tenant admins only.
            var byIdentifier = await _adminRepository.GetByIdentifierForLoginAsync(
                request.Identifier,
                requestedTenantId,
                ct
            );
            return new ResolvedAdminResult(byIdentifier, null, IsPendingPath: false, null);
        }

        // Passwordless path (SSO / SAML / magic link / phone OTP): the account comes ONLY from the server-side
        // ticket — never from the client-supplied identifier — and a password must not be mixed in.
        if (!string.IsNullOrEmpty(request.Password))
        {
            return new ResolvedAdminResult(
                null,
                null,
                true,
                Error.Validation(ErrorCodes.ValidationFailed, _l["twoFactor.pendingTokenExclusive"])
            );
        }

        var ticket = await _pendingTickets.PeekAsync(pendingToken, ct);
        if (ticket is null || ticket.CustomerAccountId is not null || ticket.AdminId == Guid.Empty)
        {
            return new ResolvedAdminResult(
                null,
                null,
                true,
                Error.Unauthorized(ErrorCodes.InvalidToken, _l["auth.sessionExpired"])
            );
        }

        var admin = await _adminRepository.GetByIdTrackedWithTenantAsync(ticket.AdminId, ct);
        if (
            admin is not null
            && !string.IsNullOrWhiteSpace(request.Identifier)
            && !string.Equals(
                request.Identifier,
                admin.Username,
                StringComparison.OrdinalIgnoreCase
            )
            && !string.Equals(request.Identifier, admin.Email, StringComparison.OrdinalIgnoreCase)
        )
        {
            // A ticket can only ever finish the account it was issued for.
            return new ResolvedAdminResult(
                null,
                null,
                true,
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        return new ResolvedAdminResult(admin, ticket, IsPendingPath: true, null);
    }

    private async Task<Error?> ValidateAdminEligibilityAsync(
        AdminEntity admin,
        CancellationToken ct
    )
    {
        if (admin.Tenant is { IsSuspended: true })
        {
            var locKey =
                admin.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                $"Tenant is {admin.Tenant.SuspensionType} (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (
            admin.TenantId.HasValue
            && admin.Tenant is not null
            && (!admin.Tenant.IsActive || admin.Tenant.IsDeleted)
        )
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Tenant is deactivated or deleted (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantDeactivated"]);
        }

        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Account deactivated (2FA)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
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

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                $"Account locked until {admin.LockoutEnd:g} (2FA)",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.AccountLocked,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        return null;
    }

    private async Task<Error?> VerifyTotpOrBackupCodeAsync(
        AdminEntity admin,
        string code,
        string? pendingToken,
        CancellationToken ct
    )
    {
        if (!admin.IsTwoFactorEnabled || string.IsNullOrEmpty(admin.TwoFactorSecret))
            return Error.Validation(ErrorCodes.TwoFactorNotEnabled, _l["twoFactor.notEnabled"]);

        var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
            admin,
            code,
            _tfaService,
            _distributedCache,
            ct
        );
        if (totpStatus == TotpVerificationStatus.Replayed)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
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
            && !admin.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode)
        )
        {
            await RecordFailed2FAAttemptAsync(admin, "Invalid 2FA verification code", ct);
            if (!string.IsNullOrWhiteSpace(pendingToken))
                await _pendingTickets.RecordFailureAsync(pendingToken, ct);

            return Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"]);
        }

        return null;
    }
}
