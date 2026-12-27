using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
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
        Guid userId,
        string methodUsed,
        CancellationToken ct = default
    )
    {
        if (_currentUser.IsImpersonating)
        {
            throw new InvalidOperationException(
                "Sudo elevation tickets cannot be issued while impersonating another operator."
            );
        }

        var sessionHash = ResolveCurrentSessionHash();
        if (string.IsNullOrEmpty(sessionHash))
        {
            throw new InvalidOperationException(
                "Cannot issue a session-bound Sudo ticket without an active 'sid' or 'jti' session claim."
            );
        }

        var user = await _userRepository.GetWithRolesAsync(userId, ct)
            ?? throw new InvalidOperationException($"Operator '{userId}' not found.");
        var policyEval = await EvaluateFactorPolicyAsync(user, ct);

        return await IssueBoundTicketInternalAsync(
            userId,
            sessionHash,
            methodUsed,
            policyEval.MandatoryFactorPolicy,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<Result<SudoVerifyResponseDto>> VerifyAndIssueAsync(
        Guid userId,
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
                    "Sudo verification is not permitted while impersonating another operator."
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

        var lockoutCheck = await EnsureNotLockedOutAsync(userId, ct);
        if (lockoutCheck.IsFailure)
        {
            return lockoutCheck.Error;
        }

        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (IsOperationalUserUnavailableForSudo(user))
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                L("sudo.userAccountInactive", "Operator account is inactive.")
            );
        }

        var policyEval = await EvaluateFactorPolicyAsync(user!, ct);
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
                $"UserId={userId}; RequestedMethod={method}; Policy={policyEval.MandatoryFactorPolicy}",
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
                && !string.IsNullOrEmpty(user.PasswordHash)
                && _passwordHasher.Verify(request.Password, user.PasswordHash);
        }
        else if (method == "totp")
        {
            var trimmedCode = request.TotpCode?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmedCode) && user.IsTwoFactorEnabled)
            {
                // Serialize 2FA/backup-code state checks per user using the shared lock key (MFA-04).
                await using var verifyLock = await TwoFactorAttemptLockHelper.AcquireAsync(
                    "user",
                    userId,
                    _distributedLock,
                    ct
                );

                var trackedUser = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(
                    user.Id,
                    ct
                );
                var targetUser = trackedUser ?? user;

                if (targetUser.VerifyAndConsumeBackupCode(trimmedCode, _tfaService.HashBackupCode))
                {
                    verified = true;
                }
                else
                {
                    var totpStatus = await TotpVerificationGuard.VerifyAndTrackUserTotpAsync(
                        targetUser,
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
                            $"UserId={userId}",
                            ct
                        );
                    }
                }

                if (verified && trackedUser is not null)
                {
                    await _unitOfWork.SaveChangesAsync(ct);
                }
            }
        }
        else
        {
            verified = await VerifyPasskeyAssertionAsync(userId, request.PasskeyAssertion, ct);
        }

        if (!verified)
        {
            var failureResult = await RecordFailedAttemptInternalAsync(
                userId,
                user.TenantId,
                method,
                ct
            );
            return failureResult.Error;
        }

        await ResetFailedAttemptsAsync(userId, ct);
        var ticket = await IssueBoundTicketInternalAsync(
            userId,
            sessionHash,
            method,
            policyEval.MandatoryFactorPolicy,
            ct
        );
        return ticket;
    }
}
