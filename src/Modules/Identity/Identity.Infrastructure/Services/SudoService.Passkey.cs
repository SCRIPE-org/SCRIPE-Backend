using System.Security.Cryptography;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// WebAuthn passkey ceremony initiation and assertion verification for <see cref="SudoService"/>.
/// </summary>
public sealed partial class SudoService
{
    /// <inheritdoc />
    public async Task<Result<PasskeyAuthenticationOptions>> BeginPasskeyChallengeAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var lockoutCheck = await EnsureNotLockedOutAsync(adminId, ct);
        if (lockoutCheck.IsFailure)
        {
            return lockoutCheck.Error;
        }

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null || admin.IsDeleted || !admin.IsActive)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Administrator account is inactive.");
        }

        var passkeys = await _passkeyRepository.GetByAdminIdAsync(adminId, ct);
        var activePasskeys = passkeys.Where(static p => !p.IsDeleted).ToList();
        var allowedCredentials = activePasskeys
            .Select(static p => (WebAuthnChallengeHelper.FromBase64Url(p.CredentialId), p.Transports))
            .Where(static pair => pair.Item1.Length > 0)
            .ToList();

        if (allowedCredentials.Count == 0)
        {
            return Error.Validation(
                "Identity.PasskeyNotEnrolled",
                "No active enrolled passkeys were found for this administrator."
            );
        }

        PasskeyAuthenticationBeginResult beginResult;
        try
        {
            beginResult = await _webAuthnService.BeginAuthenticationWithOptionsAsync(
                allowedCredentials,
                ct: ct
            );
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(
                ex,
                "WebAuthn sudo challenge initiation failed for admin {AdminId}.",
                adminId
            );
            return Error.Validation(ErrorCodes.ValidationFailed, ex.Message);
        }

        var b64UrlChallenge = WebAuthnChallengeHelper.ToBase64Url(beginResult.Challenge);
        var challengeToken = WebAuthnChallengeHelper.ToBase64Url(RandomNumberGenerator.GetBytes(32));
        var normalizedOrigin = NormalizeOrigin(beginResult.ResolvedOrigin);
        var challengeTtl = TimeSpan.FromMinutes(5);
        var expiresAtUtc = DateTime.UtcNow.Add(challengeTtl);

        var challengeEntity = new WebAuthnChallenge
        {
            Id = Guid.NewGuid(),
            Challenge = b64UrlChallenge,
            ChallengeToken = challengeToken,
            AdminId = adminId,
            CeremonyType = "sudo",
            ExpiresAt = expiresAtUtc,
            IsUsed = false,
            Origin = normalizedOrigin,
            OptionsJson = beginResult.OptionsJson,
        };

        await _challengeRepository.AddAsync(challengeEntity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var cachePayload = JsonSerializer.Serialize(
            new SudoChallengeCacheRecord(
                AdminId: adminId,
                ChallengeId: challengeEntity.Id,
                CeremonyType: "sudo",
                ExpiresAtUtc: expiresAtUtc,
                Origin: normalizedOrigin,
                ChallengeToken: challengeToken
            )
        );
        var cacheOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = challengeTtl,
        };

        await _distributedCache.SetStringAsync(
            BuildSudoChallengeKey(b64UrlChallenge),
            cachePayload,
            cacheOptions,
            ct
        );
        await _distributedCache.SetStringAsync(
            BuildSudoChallengeTokenKey(challengeToken),
            cachePayload,
            cacheOptions,
            ct
        );

        var allowCreds = allowedCredentials
            .Select(static ac => new AllowCredential(
                WebAuthnChallengeHelper.ToBase64Url(ac.Item1),
                "public-key",
                WebAuthnChallengeHelper.ParseTransportsCsv(ac.Transports)?.ToList()
            ))
            .ToList();

        return new PasskeyAuthenticationOptions(
            Challenge: b64UrlChallenge,
            RpId: beginResult.Options.RpId,
            Timeout: beginResult.Options.Timeout,
            AllowCredentials: allowCreds,
            UserVerification: beginResult.Options.UserVerification,
            ChallengeToken: challengeToken
        );
    }

    private async Task<bool> VerifyPasskeyAssertionAsync(
        Guid adminId,
        VerifyPasskeyAuthenticationRequest? assertion,
        CancellationToken ct
    )
    {
        if (
            assertion is null
            || string.IsNullOrWhiteSpace(assertion.CredentialIdBase64)
            || string.IsNullOrWhiteSpace(assertion.AuthenticatorDataBase64)
            || string.IsNullOrWhiteSpace(assertion.ClientDataJsonBase64)
            || string.IsNullOrWhiteSpace(assertion.SignatureBase64)
            || string.IsNullOrWhiteSpace(assertion.ChallengeToken)
        )
        {
            return false;
        }

        var passkey = await FindOwnedPasskeyAsync(assertion.CredentialIdBase64, ct);
        if (passkey is null || passkey.IsDeleted || passkey.AdminId != adminId)
        {
            return false;
        }

        var rawChallenge =
            WebAuthnChallengeHelper.GetRawChallengeFromClientDataJson(
                assertion.ClientDataJsonBase64,
                _logger
            )
            ?? WebAuthnChallengeHelper.GetChallengeFromClientDataJson(
                assertion.ClientDataJsonBase64,
                _logger
            );
        if (string.IsNullOrWhiteSpace(rawChallenge))
        {
            return false;
        }

        var clientOrigin = NormalizeOrigin(
            WebAuthnChallengeHelper.GetOriginFromClientDataJson(assertion.ClientDataJsonBase64)
        );
        var (b64Url, padded, raw) = WebAuthnChallengeHelper.NormalizeChallengeVariations(rawChallenge);
        var challengeToken = assertion.ChallengeToken.Trim();

        WebAuthnChallenge? consumedChallenge = null;
        foreach (
            var variant in new[] { b64Url, padded, raw }
                .Where(static s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.Ordinal)
        )
        {
            consumedChallenge = await _challengeRepository.ConsumeAtomicallyAsync(
                variant,
                "sudo",
                adminId,
                clientOrigin,
                challengeToken,
                ct
            );
            if (consumedChallenge is not null)
            {
                break;
            }
        }

        await EvictSudoChallengeCacheAsync(b64Url, padded, raw, challengeToken, ct);

        if (
            consumedChallenge is null
            || consumedChallenge.AdminId != adminId
            || !string.Equals(consumedChallenge.CeremonyType, "sudo", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(consumedChallenge.OptionsJson)
        )
        {
            return false;
        }

        var credentialIdBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.CredentialId);
        var publicKeyBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.PublicKey);
        if (credentialIdBytes.Length == 0 || publicKeyBytes.Length == 0)
        {
            return false;
        }

        byte[]? userHandleBytes = string.IsNullOrWhiteSpace(assertion.UserHandleBase64)
            ? null
            : WebAuthnChallengeHelper.FromBase64Url(assertion.UserHandleBase64);

        try
        {
            var verified = await _webAuthnService.VerifyAssertionWithOptionsAsync(
                consumedChallenge.OptionsJson,
                credentialIdBytes,
                publicKeyBytes,
                passkey.SignatureCounter,
                assertion.AuthenticatorDataBase64,
                assertion.ClientDataJsonBase64,
                assertion.SignatureBase64,
                userHandle: userHandleBytes,
                isUserHandleOwner: (_, handle, _) =>
                    Task.FromResult(
                        handle is null
                        || handle.Length == 0
                        || (
                            passkey.UserHandle is { Length: > 0 }
                                ? passkey.UserHandle.SequenceEqual(handle)
                                : handle.Length == 16 && new Guid(handle) == adminId
                        )
                    ),
                expectedOrigin: consumedChallenge.Origin,
                ct: ct
            );

            passkey.SignatureCounter = verified.NewSignCount;
            passkey.IsBackedUp = verified.IsBackedUp;
            passkey.LastUsedAt = DateTime.UtcNow;
            _passkeyRepository.Update(passkey);
            await _unitOfWork.SaveChangesAsync(ct);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "WebAuthn Sudo assertion verification failed for Admin {AdminId}", adminId);
            return false;
        }
    }

    private async Task<AdminPasskey?> FindOwnedPasskeyAsync(string credentialIdInput, CancellationToken ct)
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
