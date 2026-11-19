using Core.Application.Common;
using Core.Application.Localization;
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
        if (ticket is null || ticket.UserId is not null || ticket.AdminId == Guid.Empty)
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

    private Error? ValidateAdminEligibility(AdminEntity admin)
    {
        if (admin.Tenant is { IsSuspended: true })
        {
            var locKey =
                admin.Tenant.SuspensionType == "Canceled"
                    ? "auth.tenantCanceled"
                    : "auth.tenantSuspended";
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
        }

        if (!admin.IsActive)
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
            return Error.Unauthorized(ErrorCodes.AccountLocked, _l["auth.accountLocked"]);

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

        var isBackupCode = false;
        if (!admin.VerifyTotpCode(code, _tfaService.VerifyCode))
        {
            if (admin.VerifyAndConsumeBackupCode(code, _tfaService.HashBackupCode))
            {
                isBackupCode = true;
            }
            else
            {
                // Count failures on both the account (lockout) and the ticket (≤5 attempts).
                admin.RecordFailedAttempt(
                    _securityOptions.MaxFailedAttempts,
                    _securityOptions.LockoutMinutes
                );
                await _unitOfWork.SaveChangesAsync(ct);
                if (!string.IsNullOrWhiteSpace(pendingToken))
                    await _pendingTickets.RecordFailureAsync(pendingToken, ct);

                return Error.Validation(
                    ErrorCodes.TwoFactorInvalidCode,
                    _l["twoFactor.invalidCode"]
                );
            }
        }

        if (!isBackupCode && !admin.CheckAndTrackTotpReplay(code, _tfaService.HashCode))
        {
            return Error.Validation(
                ErrorCodes.TwoFactorCodeAlreadyUsed,
                _l["twoFactor.codeAlreadyUsed"]
            );
        }

        return null;
    }
}
