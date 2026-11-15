using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Partial implementation of <see cref="VerifyPasskeyAuthenticationHandler"/>.
/// </summary>
public sealed partial class VerifyPasskeyAuthenticationHandler
{
    /// <summary>
    /// Validates the WebAuthn challenge, checks account eligibility, and verifies the cryptographic assertion.
    /// </summary>
    private async Task<Result<Identity.Domain.Entities.Admin>> VerifyChallengeAndAssertionAsync(
        AdminPasskey passkey,
        Guid adminId,
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        var rawChallenge =
            WebAuthnChallengeHelper.GetRawChallengeFromClientDataJson(
                request.ClientDataJsonBase64,
                _logger
            )
            ?? WebAuthnChallengeHelper.GetChallengeFromClientDataJson(
                request.ClientDataJsonBase64,
                _logger
            );
        if (string.IsNullOrEmpty(rawChallenge))
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                "Invalid ClientDataJson format."
            );
        }

        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(
            rawChallenge
        );

        CachedWebAuthnChallenge? cachedChallenge = null;
        if (_cache != null)
        {
            if (
                !_cache.TryGetValue($"passkey_challenge:{b64Url}", out cachedChallenge)
                && !_cache.TryGetValue($"passkey_challenge:{padded}", out cachedChallenge)
                && !_cache.TryGetValue($"passkey_challenge:{raw}", out cachedChallenge)
                && !_cache.TryGetValue($"passkey_assertion_challenge:{b64Url}", out cachedChallenge)
                && !_cache.TryGetValue($"passkey_assertion_challenge:{padded}", out cachedChallenge)
            )
            {
                cachedChallenge = null;
            }
        }

        WebAuthnChallenge? challenge = null;
        byte[]? challengeBytes = null;

        if (cachedChallenge != null)
        {
            if (cachedChallenge.AdminId.HasValue && cachedChallenge.AdminId.Value != adminId)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }
            challengeBytes = cachedChallenge.ChallengeBytes;
        }
        else
        {
            challenge =
                await _challengeRepository.GetByChallengeAsync(padded, "authentication", ct)
                ?? await _challengeRepository.GetByChallengeAsync(b64Url, "authentication", ct)
                ?? await _challengeRepository.GetByChallengeAsync(raw, "authentication", ct);

            if (challenge is null)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    "No valid authentication challenge found. Please restart login."
                );
            }

            if (challenge.AdminId.HasValue && challenge.AdminId.Value != adminId)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            challengeBytes = WebAuthnChallengeHelper.FromBase64Url(challenge.Challenge);
        }

        if (challengeBytes == null || challengeBytes.Length == 0)
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                "No valid authentication challenge found. Please restart login."
            );
        }

        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (!admin.IsActive)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Account deactivated (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountDeactivated"]);
        }

        if (!admin.IsAccountActivated)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Account not activated (passkey)",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                _l["auth.accountNotActivated"]
            );
        }

        if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
        {
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Account locked out (passkey)",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.accountLocked"]);
        }

        try
        {
            var credentialIdBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.CredentialId);
            var publicKeyBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.PublicKey);
            if (credentialIdBytes.Length == 0 || publicKeyBytes.Length == 0)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid passkey credential format in storage."
                );
            }

            var (_, newSignCount, _) = await _webAuthnService.VerifyAssertionAsync(
                challengeBytes,
                credentialIdBytes,
                publicKeyBytes,
                passkey.SignatureCounter,
                request.AuthenticatorDataBase64,
                request.ClientDataJsonBase64,
                request.SignatureBase64
            );

            passkey.SignatureCounter = newSignCount;
            passkey.LastUsedAt = DateTime.UtcNow;

            if (_cache != null)
            {
                _cache.Remove($"passkey_challenge:{b64Url}");
                _cache.Remove($"passkey_challenge:{padded}");
                _cache.Remove($"passkey_challenge:{raw}");
                _cache.Remove($"passkey_assertion_challenge:{b64Url}");
                _cache.Remove($"passkey_assertion_challenge:{padded}");
            }

            var challengeIdToMark = challenge?.Id ?? cachedChallenge?.ChallengeId;
            if (challengeIdToMark.HasValue)
            {
                await _challengeRepository.MarkAsUsedAsync(challengeIdToMark.Value, ct);
            }
            else
            {
                var dbChallenge = await _challengeRepository.GetByChallengeAsync(padded, "authentication", ct)
                    ?? await _challengeRepository.GetByChallengeAsync(b64Url, "authentication", ct)
                    ?? await _challengeRepository.GetByChallengeAsync(raw, "authentication", ct);
                if (dbChallenge != null && !dbChallenge.IsUsed)
                {
                    await _challengeRepository.MarkAsUsedAsync(dbChallenge.Id, ct);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Passkey assertion verification failed for admin {AdminId}",
                adminId
            );

            admin.FailedLoginAttempts++;
            var securityOpts = _securityOptions.Value;
            if (admin.FailedLoginAttempts >= securityOpts.MaxFailedAttempts)
            {
                admin.LockoutEnd = DateTime.UtcNow.AddMinutes(securityOpts.LockoutMinutes);
                _logger.LogWarning(
                    "Admin {AdminId} account locked out due to multiple failed passkey verification attempts.",
                    adminId
                );
            }
            await _unitOfWork.SaveChangesAsync(ct);

            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Passkey assertion failed",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        return admin;
    }
}
