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

        bool verified;
        if (method == "password")
        {
            verified =
                !string.IsNullOrEmpty(request.Password)
                && !string.IsNullOrEmpty(admin.PasswordHash)
                && _passwordHasher.Verify(request.Password, admin.PasswordHash);
        }
        else if (method == "totp")
        {
            verified =
                !string.IsNullOrWhiteSpace(request.TotpCode)
                && !string.IsNullOrWhiteSpace(admin.TwoFactorSecret)
                && _tfaService.VerifyCode(admin.TwoFactorSecret, request.TotpCode.Trim());
        }
        else
        {
            verified = await VerifyPasskeyAssertionAsync(adminId, request.PasskeyAssertion, ct);
        }

        if (!verified)
        {
            var failureResult = await RecordFailedAttemptAsync(adminId, method, ct);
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

    private async Task<SudoVerifyResponseDto> IssueBoundTicketInternalAsync(
        Guid adminId,
        string sessionHash,
        string methodUsed,
        string mandatoryFactorPolicy,
        CancellationToken ct
    )
    {
        var normalizedMethod = methodUsed.Trim().ToLowerInvariant();
        var issuedAtUtc = DateTime.UtcNow;
        var expiresAtUtc = issuedAtUtc.Add(ElevationTtl);
        var ticketJti = Guid.NewGuid().ToString("N");

        var payload = new SudoTicketPayload(
            TicketJti: ticketJti,
            AdminId: adminId,
            SessionHash: sessionHash,
            MethodUsed: normalizedMethod,
            IssuedAtUnix: new DateTimeOffset(issuedAtUtc).ToUnixTimeSeconds(),
            ExpiresAtUnix: new DateTimeOffset(expiresAtUtc).ToUnixTimeSeconds()
        );

        var signedToken = SignTicket(payload);
        var tokenSha256 = ComputeSha256Hex(signedToken);

        var cacheRecord = new SudoTicketCacheRecord(
            TicketJti: ticketJti,
            AdminId: adminId,
            SessionHash: sessionHash,
            MethodUsed: normalizedMethod,
            TokenSha256: tokenSha256,
            IssuedAtUtc: issuedAtUtc,
            ExpiresAtUtc: expiresAtUtc
        );

        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = new DateTimeOffset(expiresAtUtc),
        };

        var sessionKey = BuildSessionKey(adminId, sessionHash);
        var previousJti = await _distributedCache.GetStringAsync(sessionKey, ct);
        if (!string.IsNullOrWhiteSpace(previousJti))
        {
            await _distributedCache.RemoveAsync(BuildTicketKey(previousJti), ct);
        }

        await _distributedCache.SetStringAsync(
            BuildTicketKey(ticketJti),
            JsonSerializer.Serialize(cacheRecord),
            entryOptions,
            ct
        );
        await _distributedCache.SetStringAsync(sessionKey, ticketJti, entryOptions, ct);

        await _auditService.LogSecurityEventAsync(
            "SudoElevated",
            $"AdminId={adminId}; Method={normalizedMethod}; Policy={mandatoryFactorPolicy}; ExpiresAtUtc={expiresAtUtc:O}",
            ct
        );

        return new SudoVerifyResponseDto(
            IsActive: true,
            SudoToken: signedToken,
            ExpiresAtUtc: expiresAtUtc,
            MethodUsed: normalizedMethod,
            ExpiresInSeconds: ElevationTtlSeconds,
            MandatoryFactorPolicy: mandatoryFactorPolicy
        );
    }

    private async Task<AdminPasskey?> FindOwnedPasskeyAsync(
        string credentialIdInput,
        CancellationToken ct
    )
    {
        var rawBytes = WebAuthnChallengeHelper.FromBase64Url(credentialIdInput);
        if (rawBytes.Length > 0)
        {
            var b64Url = WebAuthnChallengeHelper.ToBase64Url(rawBytes);
            var std = Convert.ToBase64String(rawBytes);
            var byB64Url = await _passkeyRepository.GetByCredentialIdAsync(b64Url, ct);
            if (byB64Url is not null)
            {
                return byB64Url;
            }

            if (!string.Equals(b64Url, std, StringComparison.Ordinal))
            {
                var byStd = await _passkeyRepository.GetByCredentialIdAsync(std, ct);
                if (byStd is not null)
                {
                    return byStd;
                }
            }
        }

        return await _passkeyRepository.GetByCredentialIdAsync(credentialIdInput.Trim(), ct);
    }
}
