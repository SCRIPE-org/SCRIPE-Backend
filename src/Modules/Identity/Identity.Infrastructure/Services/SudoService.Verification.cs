using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Passkey;
using Identity.Application.Commands.Auth;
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
                L(
                    "sudo.impersonationForbidden",
                    "Sudo verification is not permitted while impersonating another administrator."
                )
            );
        }

        var sessionHash = ResolveCurrentSessionHash();
        if (string.IsNullOrEmpty(sessionHash))
        {
            return Error.Unauthorized(
                "Identity.SessionContextMissing",
                L(
                    "sudo.sessionContextMissing",
                    "Current authentication session lacks a valid 'sid' or 'jti' claim required to bind a Sudo ticket."
                )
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
                L("sudo.adminAccountInactive", "Administrator account is inactive.")
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(admin, ct);
        var method = request.Method?.Trim().ToLowerInvariant() ?? string.Empty;

        if (method is not ("passkey" or "totp" or "password"))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                L("sudo.invalidMethod", "Sudo method must be 'passkey', 'totp', or 'password'.")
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
                    L(
                        "sudo.policyRequiresPasskey",
                        "Account security policy requires a FIDO2 Passkey for Sudo step-up. Fallback to a weaker factor is prohibited."
                    )
                );
            }

            if (policyEval.MandatoryFactorPolicy == PolicyTwoFactorRequired && method == "password")
            {
                return Error.Forbidden(
                    "Identity.SudoPolicyDowngradeRefused",
                    L(
                        "sudo.policyRequiresTwoFactor",
                        "Account or tenant security policy mandates multi-factor step-up (Passkey or TOTP). Password-only Sudo fallback is prohibited."
                    )
                );
            }

            return Error.Forbidden(
                "Identity.SudoFactorNotAvailable",
                L(
                    "sudo.factorNotAvailable",
                    new { method, policy = policyEval.MandatoryFactorPolicy },
                    $"Verification factor '{method}' is not enrolled or permitted under security policy '{policyEval.MandatoryFactorPolicy}'."
                )
            );
        }

        var verified = false;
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
                // Serialize 2FA/backup-code state checks per admin using the shared lock key (MFA-04).
                await using var verifyLock = await TwoFactorAttemptLockHelper.AcquireAsync(
                    "admin",
                    adminId,
                    _distributedLock,
                    ct
                );

                var trackedAdmin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(
                    admin.Id,
                    ct
                );
                var targetAdmin = trackedAdmin ?? admin;

                if (
                    targetAdmin.VerifyAndConsumeBackupCode(
                        trimmedCode,
                        _tfaService.HashBackupCode
                    )
                )
                {
                    verified = true;
                }
                else
                {
                    var totpStatus = await TotpVerificationGuard.VerifyAndTrackAdminTotpAsync(
                        targetAdmin,
                        trimmedCode,
                        _tfaService,
                        _distributedCache,
                        ct
                    );
                    if (totpStatus == TotpVerificationStatus.Valid)
                    {
                        verified = true;
                    }
                    else if (totpStatus == TotpVerificationStatus.Replayed)
                    {
                        await _auditService.LogSecurityEventAsync(
                            "SudoTotpReplayBlocked",
                            $"AdminId={adminId}",
                            ct
                        );
                    }
                }

                if (verified && trackedAdmin is not null)
                {
                    await _unitOfWork.SaveChangesAsync(ct);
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
