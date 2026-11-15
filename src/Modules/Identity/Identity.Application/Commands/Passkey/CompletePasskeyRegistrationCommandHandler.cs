using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Complete passkey registration — verifies the attestation response
/// and stores the credential (public key + metadata).
/// </summary>
public sealed class CompletePasskeyRegistrationHandler
    : IRequestHandler<CompletePasskeyRegistrationCommand, Result<PasskeyRegistrationResult>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<CompletePasskeyRegistrationHandler> _logger;
    private readonly IMemoryCache? _cache;
    private readonly INotificationService? _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="CompletePasskeyRegistrationHandler"/> class.
    /// </summary>
    public CompletePasskeyRegistrationHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        IAuditService auditService,
        IIdEncryptionService idEncryptionService,
        ILogger<CompletePasskeyRegistrationHandler> logger,
        IMemoryCache? cache = null,
        INotificationService? notificationService = null
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _auditService = auditService;
        _idEncryptionService = idEncryptionService;
        _logger = logger;
        _cache = cache;
        _notificationService = notificationService;
    }

    /// <summary>
    /// Handles the complete passkey registration operation.
    /// </summary>
    public async Task<Result<PasskeyRegistrationResult>> Handle(
        CompletePasskeyRegistrationCommand request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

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
            return Result.Failure<PasskeyRegistrationResult>(
                Error.Validation(ErrorCodes.ValidationFailed, "Invalid ClientDataJson format.")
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
                && !_cache.TryGetValue(
                    $"passkey_registration_challenge:{b64Url}",
                    out cachedChallenge
                )
                && !_cache.TryGetValue(
                    $"passkey_registration_challenge:{padded}",
                    out cachedChallenge
                )
            )
            {
                cachedChallenge = null;
            }
        }

        WebAuthnChallenge? challenge = null;
        byte[]? challengeBytes = null;

        if (cachedChallenge != null && cachedChallenge.AdminId == adminId.Value)
        {
            challengeBytes = cachedChallenge.ChallengeBytes;
        }
        else
        {
            challenge =
                await _challengeRepository.GetByChallengeAsync(padded, "registration", ct)
                ?? await _challengeRepository.GetByChallengeAsync(b64Url, "registration", ct)
                ?? await _challengeRepository.GetByChallengeAsync(raw, "registration", ct);

            if (challenge != null && challenge.AdminId == adminId.Value)
            {
                challengeBytes = WebAuthnChallengeHelper.FromBase64Url(challenge.Challenge);
            }
        }

        if (challengeBytes is null || challengeBytes.Length == 0)
            return Result.Failure<PasskeyRegistrationResult>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "No valid registration challenge found. Please restart registration."
                )
            );

        try
        {
            var (credentialId, publicKey, signCount, isDiscoverable) =
                await _webAuthnService.CompleteRegistrationAsync(
                    challengeBytes,
                    request.AttestationObjectBase64,
                    request.ClientDataJsonBase64
                );

            var credentialIdBase64 = Convert.ToBase64String(credentialId);

            if (await _passkeyRepository.CredentialExistsAsync(credentialIdBase64, ct))
                return Result.Failure<PasskeyRegistrationResult>(
                    Error.Conflict(ErrorCodes.AlreadyExists, "This passkey is already registered.")
                );

            var passkey = new AdminPasskey
            {
                Id = Guid.NewGuid(),
                AdminId = adminId.Value,
                CredentialId = credentialIdBase64,
                PublicKey = Convert.ToBase64String(publicKey),
                SignatureCounter = signCount,
                DeviceName = request.DeviceName,
                AttestationType = "none",
                Transports = request.Transports,
                IsDiscoverable = isDiscoverable,
                LastUsedAt = null,
            };

            await _passkeyRepository.AddAsync(passkey, ct);

            if (_cache != null)
            {
                _cache.Remove($"passkey_challenge:{b64Url}");
                _cache.Remove($"passkey_challenge:{padded}");
                _cache.Remove($"passkey_challenge:{raw}");
                _cache.Remove($"passkey_registration_challenge:{b64Url}");
                _cache.Remove($"passkey_registration_challenge:{padded}");
            }

            var challengeIdToMark = challenge?.Id ?? cachedChallenge?.ChallengeId;
            if (challengeIdToMark.HasValue)
            {
                await _challengeRepository.MarkAsUsedAsync(challengeIdToMark.Value, ct);
            }
            else
            {
                var dbChallenge = await _challengeRepository.GetByChallengeAsync(padded, "registration", ct)
                    ?? await _challengeRepository.GetByChallengeAsync(b64Url, "registration", ct)
                    ?? await _challengeRepository.GetByChallengeAsync(raw, "registration", ct);
                if (dbChallenge != null && !dbChallenge.IsUsed)
                {
                    await _challengeRepository.MarkAsUsedAsync(dbChallenge.Id, ct);
                }
            }
            await _unitOfWork.SaveChangesAsync(ct);

            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasskeyRegistered,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        AdminId = adminId.Value,
                        DeviceName = request.DeviceName,
                        IsDiscoverable = isDiscoverable,
                    }
                ),
                ct
            );

            if (_notificationService is not null)
            {
                await _notificationService.SendAsync(
                    "New WebAuthn Passkey Enrolled",
                    $"Hardware passkey '{request.DeviceName}' was enrolled on your enterprise account.",
                    NotificationType.Info,
                    NotificationTarget.User,
                    userId: adminId.Value,
                    tenantId: _currentUser.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/security",
                    ct: ct
                );
            }

            _logger.LogInformation(
                "Passkey registered for admin {AdminId}, device: {DeviceName}",
                adminId.Value,
                request.DeviceName
            );

            return new PasskeyRegistrationResult(
                PasskeyId: _idEncryptionService.Encrypt(passkey.Id),
                DeviceName: passkey.DeviceName,
                CredentialIdMasked: MaskCredentialId(credentialIdBase64),
                CreatedAt: DateTime.UtcNow
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Passkey registration failed for admin {AdminId}", adminId.Value);
            return Result.Failure<PasskeyRegistrationResult>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Passkey registration failed. The attestation response was invalid."
                )
            );
        }
    }

    private static string MaskCredentialId(string credentialId) =>
        credentialId.Length > 8 ? credentialId[..8] + "..." : credentialId;
}
