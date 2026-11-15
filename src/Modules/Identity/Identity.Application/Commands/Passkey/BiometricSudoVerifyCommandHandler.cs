using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Biometric Sudo Mode step-up verification handler.
/// Validates biometric passkey assertion for the authenticated admin to issue a 15-minute sudo token.
/// </summary>
public sealed class BiometricSudoVerifyHandler
    : IRequestHandler<BiometricSudoVerifyCommand, Result<SudoVerifyResult>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IAuditService _auditService;
    private readonly ILogger<BiometricSudoVerifyHandler> _logger;
    private readonly IMemoryCache? _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="BiometricSudoVerifyHandler"/> class.
    /// </summary>
    public BiometricSudoVerifyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        IAuditService auditService,
        ILogger<BiometricSudoVerifyHandler> logger,
        IMemoryCache? cache = null
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _auditService = auditService;
        _logger = logger;
        _cache = cache;
    }

    /// <summary>
    /// Handles the biometric sudo verify operation.
    /// </summary>
    public async Task<Result<SudoVerifyResult>> Handle(
        BiometricSudoVerifyCommand request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkey = await _passkeyRepository.GetByCredentialIdAsync(
            request.CredentialIdBase64,
            ct
        );
        if (passkey is null || passkey.AdminId != adminId.Value)
        {
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, "Invalid passkey credential.");
        }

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
            if (cachedChallenge.AdminId.HasValue && cachedChallenge.AdminId.Value != adminId.Value)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    "Challenge does not belong to this admin."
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
                    "No valid authentication challenge found. Please restart verification."
                );
            }

            if (challenge.AdminId.HasValue && challenge.AdminId.Value != adminId.Value)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    "Challenge does not belong to this admin."
                );
            }

            challengeBytes = WebAuthnChallengeHelper.FromBase64Url(challenge.Challenge);
        }

        if (challengeBytes == null || challengeBytes.Length == 0)
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                "No valid authentication challenge found. Please restart verification."
            );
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

            await _unitOfWork.SaveChangesAsync(ct);

            var sudoToken =
                "sudo_"
                + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var expiresAt = DateTime.UtcNow.AddMinutes(15);

            if (_cache != null)
            {
                _cache.Set(
                    $"sudo_token:{adminId.Value}:{sudoToken}",
                    true,
                    TimeSpan.FromMinutes(15)
                );
                _cache.Set(
                    $"admin_sudo_active:{adminId.Value}",
                    expiresAt,
                    TimeSpan.FromMinutes(15)
                );
            }

            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.BiometricSudoVerified,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        AdminId = adminId.Value,
                        PasskeyId = passkey.Id,
                        DeviceName = passkey.DeviceName,
                        ExpiresAt = expiresAt,
                    }
                ),
                ct
            );

            _logger.LogInformation(
                "Biometric sudo mode verified for admin {AdminId} using passkey {PasskeyId}",
                adminId.Value,
                passkey.Id
            );

            return new SudoVerifyResult(
                sudoToken,
                expiresAt,
                true,
                (int)Math.Max(1, (expiresAt - DateTime.UtcNow).TotalSeconds)
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Biometric sudo verification failed for admin {AdminId}",
                adminId.Value
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                "Biometric assertion verification failed."
            );
        }
    }
}
