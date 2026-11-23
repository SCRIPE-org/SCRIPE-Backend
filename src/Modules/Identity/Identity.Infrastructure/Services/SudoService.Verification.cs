using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Step-up credential verification and HMAC-SHA256 ticket issuance for
/// <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    /// <inheritdoc />
    public async Task<SudoVerifyResponseDto> IssueElevationTicketAsync(
        Guid adminId,
        string methodUsed,
        CancellationToken ct = default
    )
    {
        if (_currentUser.IsImpersonating)
        {
            throw new InvalidOperationException(
                "Sudo elevation tickets cannot be issued while impersonating another administrator."
            );
        }

        var sessionHash = ResolveCurrentSessionHash();
        if (string.IsNullOrEmpty(sessionHash))
        {
            throw new InvalidOperationException(
                "Cannot issue a session-bound Sudo ticket without an active 'sid' or 'jti' session claim."
            );
        }

        var admin =
            await _adminRepository.GetWithRolesAsync(adminId, ct)
            ?? throw new InvalidOperationException($"Administrator '{adminId}' not found.");
        var policyEval = await EvaluateFactorPolicyAsync(admin, ct);

        return await IssueBoundTicketInternalAsync(
            adminId,
            sessionHash,
            methodUsed,
            policyEval.MandatoryFactorPolicy,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<Result<SudoVerifyResponseDto>> VerifyAndIssueAsync(
        Guid adminId,
        VerifySudoRequest request,
        CancellationToken ct = default
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Sudo verification is not permitted while impersonating another administrator."
            );
        }

        var sessionHash = ResolveCurrentSessionHash();
        if (string.IsNullOrEmpty(sessionHash))
        {
            return Error.Unauthorized(
                "Identity.SessionContextMissing",
                "Current authentication session lacks a valid 'sid' or 'jti' claim required to bind a Sudo ticket."
            );
        }

        var lockoutCheck = await EnsureNotLockedOutAsync(adminId, ct);
        if (lockoutCheck.IsFailure)
        {
            return lockoutCheck.Error;
        }

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null || admin.IsDeleted || !admin.IsActive)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                "Administrator account is inactive."
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(admin, ct);
        var method = request.Method?.Trim().ToLowerInvariant() ?? string.Empty;

        if (method is not ("passkey" or "totp" or "password"))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Sudo method must be 'passkey', 'totp', or 'password'."
            );
        }

        if (!policyEval.AvailableMethods.Contains(method, StringComparer.Ordinal))
        {
            await _auditService.LogSecurityEventAsync(
                "SudoPolicyDowngradeRefused",
                $"AdminId={adminId}; RequestedMethod={method}; Policy={policyEval.MandatoryFactorPolicy}",
                ct
            );

            if (
                policyEval.MandatoryFactorPolicy == PolicyPasskeyRequired
                && method is "password" or "totp"
            )
            {
                return Error.Forbidden(
                    "Identity.SudoPolicyDowngradeRefused",
                    "Account security policy requires a FIDO2 Passkey for Sudo step-up. Fallback to a weaker factor is prohibited."
                );
            }

            if (policyEval.MandatoryFactorPolicy == PolicyTwoFactorRequired && method == "password")
            {
                return Error.Forbidden(
                    "Identity.SudoPolicyDowngradeRefused",
                    "Account or tenant security policy mandates multi-factor step-up (Passkey or TOTP). Password-only Sudo fallback is prohibited."
                );
            }

            return Error.Forbidden(
                "Identity.SudoFactorNotAvailable",
                $"Verification factor '{method}' is not enrolled or permitted under security policy '{policyEval.MandatoryFactorPolicy}'."
            );
        }

        var verified = false;
        var requiresAdminPersistence = false;
        if (method == "password")
        {
            verified =
                !string.IsNullOrEmpty(request.Password)
                && !string.IsNullOrEmpty(admin.PasswordHash)
                && _passwordHasher.Verify(request.Password, admin.PasswordHash);
        }
        else if (method == "totp")
        {
            var trimmedCode = request.TotpCode?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmedCode) && admin.IsTwoFactorEnabled)
            {
                if (admin.VerifyAndConsumeBackupCode(trimmedCode, _tfaService.HashBackupCode))
                {
                    verified = true;
                    requiresAdminPersistence = true;
                }
                else if (
                    !string.IsNullOrWhiteSpace(admin.TwoFactorSecret)
                    && _tfaService.VerifyCode(admin.TwoFactorSecret, trimmedCode)
                )
                {
                    if (admin.CheckAndTrackTotpReplay(trimmedCode, _tfaService.HashCode))
                    {
                        verified = true;
                        requiresAdminPersistence = true;
                    }
                    else
                    {
                        await _auditService.LogSecurityEventAsync(
                            "SudoTotpReplayBlocked",
                            $"AdminId={adminId}",
                            ct
                        );
                    }
                }
            }
        }
        else
        {
            verified = await VerifyPasskeyAssertionAsync(adminId, request.PasskeyAssertion, ct);
        }

        if (!verified)
        {
            var failureResult = await RecordFailedAttemptInternalAsync(
                adminId,
                admin.TenantId,
                method,
                ct
            );
            return failureResult.Error;
        }

        if (requiresAdminPersistence)
        {
            var trackedAdmin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(admin.Id, ct);
            if (trackedAdmin is not null)
            {
                trackedAdmin.BackupCodesJson = admin.BackupCodesJson;
                trackedAdmin.LastTwoFactorCodeUsed = admin.LastTwoFactorCodeUsed;
                trackedAdmin.LastTwoFactorCodeUsedAt = admin.LastTwoFactorCodeUsedAt;
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        await ResetFailedAttemptsAsync(adminId, ct);
        var ticket = await IssueBoundTicketInternalAsync(
            adminId,
            sessionHash,
            method,
            policyEval.MandatoryFactorPolicy,
            ct
        );
        return ticket;
    }
}
