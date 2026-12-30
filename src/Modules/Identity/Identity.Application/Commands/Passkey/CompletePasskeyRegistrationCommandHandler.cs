using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Complete passkey registration — atomically consumes the stored challenge, verifies
/// the attestation via <c>Fido2NetLib</c>, and persists the credential with AAGUID and backup metadata.
/// </summary>
public sealed partial class CompletePasskeyRegistrationHandler
    : IRequestHandler<CompletePasskeyRegistrationCommand, Result<PasskeyRegistrationResult>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly IAuditService _auditService;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<CompletePasskeyRegistrationHandler> _logger;
    private readonly IMemoryCache? _cache;
    private readonly INotificationService? _notificationService;
    private readonly IDistributedCache? _distributedCache;
    private readonly ISudoService? _sudoService;
    private readonly ILocalizer? _l;
    private readonly IUserRepository? _userRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="CompletePasskeyRegistrationHandler"/> class.
    /// </summary>
    public CompletePasskeyRegistrationHandler(
        ICurrentUser currentUser,
        IUserPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        IAuditService auditService,
        IIdEncryptionService idEncryptionService,
        ILogger<CompletePasskeyRegistrationHandler> logger,
        IMemoryCache? cache = null,
        INotificationService? notificationService = null,
        IDistributedCache? distributedCache = null,
        ISudoService? sudoService = null,
        ILocalizer? localizer = null,
        IUserRepository? userRepository = null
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
        _distributedCache = distributedCache;
        _sudoService = sudoService;
        _l = localizer;
        _userRepository = userRepository;
    }

    /// <summary>
    /// Handles the complete passkey registration operation.
    /// </summary>
    public async Task<Result<PasskeyRegistrationResult>> Handle(
        CompletePasskeyRegistrationCommand request,
        CancellationToken ct
    )
    {
        var userId = _currentUser.Id;
        if (!userId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.Unauthorized,
                L("auth.notAuthenticated", "Authentication required")
            );

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                L(
                    "passkey.impersonationForbidden",
                    "Passkey registration is forbidden while impersonating another operator."
                )
            );
        }

        // Atomically consume the challenge on the first verification attempt to block replay races.
        var consumedChallenge = await PasskeyChallengeStore.ConsumeAtomicallyAsync(
            _challengeRepository,
            request.ClientDataJsonBase64,
            "registration",
            userId.Value,
            request.ChallengeToken,
            _distributedCache,
            _cache,
            ct
        );

        if (consumedChallenge is null || string.IsNullOrWhiteSpace(consumedChallenge.OptionsJson))
        {
            return Result.Failure<PasskeyRegistrationResult>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    L(
                        "passkey.registrationChallengeInvalid",
                        "No valid registration challenge found. Please restart registration."
                    )
                )
            );
        }

        // Derive authoritative attachment mode from the server-stored CredentialCreateOptions JSON,
        // ignoring client attestationMode tampering if it conflicts.
        var (serverAttachmentMode, resolvedRpId) = ResolveCeremonyMetadataFromOptionsJson(
            consumedChallenge.OptionsJson
        );

        byte[]? clientCredentialId = string.IsNullOrWhiteSpace(request.CredentialIdBase64)
            ? null
            : WebAuthnChallengeHelper.FromBase64Url(request.CredentialIdBase64);

        try
        {
            var verified = await _webAuthnService.CompleteRegistrationWithOptionsAsync(
                consumedChallenge.OptionsJson,
                clientCredentialId,
                request.AttestationObjectBase64,
                request.ClientDataJsonBase64,
                request.Transports,
                isCredentialUnique: async (credId, token) =>
                    !await CredentialExistsAnyEncodingAsync(credId, token),
                expectedOrigin: consumedChallenge.Origin,
                ct: ct
            );

            if (await CredentialExistsAnyEncodingAsync(verified.CredentialId, ct))
            {
                return Result.Failure<PasskeyRegistrationResult>(
                    Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        L("passkey.alreadyRegistered", "This passkey is already registered.")
                    )
                );
            }

            var credentialIdB64Url = WebAuthnChallengeHelper.ToBase64Url(verified.CredentialId);
            var publicKeyB64Url = WebAuthnChallengeHelper.ToBase64Url(verified.PublicKey);
            var aaguidString = verified.AaGuid.ToString("D");

            Identity.Domain.Entities.User? owningUser = null;
            if (_userRepository is not null)
            {
                owningUser = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(
                    userId.Value,
                    ct
                );
            }

            var passkeyTenantId = owningUser is not null
                ? owningUser.TenantId
                : (_currentUser.ClaimTenantId ?? _currentUser.TenantId);

            var passkey = new UserPasskey
            {
                Id = Guid.NewGuid(),
                UserId = userId.Value,
                TenantId = passkeyTenantId,
                CredentialId = credentialIdB64Url,
                PublicKey = publicKeyB64Url,
                SignatureCounter = verified.SignCount,
                Aaguid = aaguidString,
                DeviceName = request.DeviceName.Trim(),
                AttestationType = verified.AttestationType,
                Transports = WebAuthnChallengeHelper.SerializeTransports(verified.Transports),
                IsDiscoverable = verified.IsDiscoverable,
                AttachmentMode = serverAttachmentMode,
                DeviceType = verified.DeviceType,
                IsBackedUp = verified.IsBackedUp,
                UserHandle = userId.Value.ToByteArray(),
                RpId = consumedChallenge.RpId ?? resolvedRpId,
                RegistrationOrigin = consumedChallenge.Origin,
                LastUsedAt = null,
            };

            await _passkeyRepository.AddAsync(passkey, ct);
            if (owningUser is { RequireMfaReEnrollment: true })
            {
                owningUser.RequireMfaReEnrollment = false;
            }
            await _unitOfWork.SaveChangesAsync(ct);

            // SUDO-01: Clear prior weak-factor Sudo tickets after enrolling a stronger factor.
            if (_sudoService is not null)
                await _sudoService.LockAsync(userId.Value, ct);

            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.PasskeyRegistered,
                JsonSerializer.Serialize(
                    new
                    {
                        UserId = userId.Value,
                        DeviceName = passkey.DeviceName,
                        IsDiscoverable = passkey.IsDiscoverable,
                        AttachmentMode = passkey.AttachmentMode,
                        DeviceType = passkey.DeviceType,
                        IsBackedUp = passkey.IsBackedUp,
                        Aaguid = passkey.Aaguid,
                    }
                ),
                ct
            );

            if (_notificationService is not null)
            {
                try
                {
                    await _notificationService.SendAsync(
                        "New WebAuthn Passkey Enrolled",
                        $"Hardware passkey '{passkey.DeviceName}' was enrolled on your enterprise account.",
                        NotificationType.Info,
                        NotificationTarget.User,
                        userId: userId.Value,
                        tenantId: _currentUser.TenantId,
                        category: NotificationCategory.Security,
                        actionUrl: "/account/security",
                        ct: ct
                    );
                }
                catch (Exception notifEx)
                {
                    _logger.LogWarning(
                        notifEx,
                        "Non-fatal failure dispatching passkey registration notification for user {UserId}",
                        userId.Value
                    );
                }
            }

            _logger.LogInformation(
                "Passkey registered for user {UserId}, device: {DeviceName}, mode: {Mode}, deviceType: {DeviceType}",
                userId.Value,
                passkey.DeviceName,
                passkey.AttachmentMode,
                passkey.DeviceType
            );

            return new PasskeyRegistrationResult(
                PasskeyId: _idEncryptionService.Encrypt(passkey.Id),
                DeviceName: passkey.DeviceName,
                CredentialIdMasked: Services.PasskeyAaguidCatalog.MaskCredentialId(
                    credentialIdB64Url
                ),
                CreatedAt: DateTime.UtcNow
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Passkey registration failed for user {UserId}", userId.Value);
            return Result.Failure<PasskeyRegistrationResult>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    L(
                        "passkey.registrationFailed",
                        "Passkey registration failed. The attestation response was invalid."
                    )
                )
            );
        }
    }
}
