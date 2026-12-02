using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Biometric Sudo Mode step-up verification handler.
/// Atomically consumes the WebAuthn challenge, validates the assertion via <c>Fido2NetLib</c>,
/// respects distributed brute-force lockouts, and issues a session-bound HMAC ticket via <see cref="ISudoService"/>.
/// </summary>
public sealed class BiometricSudoVerifyHandler
    : IRequestHandler<BiometricSudoVerifyCommand, Result<SudoVerifyResult>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IWebAuthnChallengeRepository _challengeRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IWebAuthnService _webAuthnService;
    private readonly ISudoService _sudoService;
    private readonly IAuditService _auditService;
    private readonly ILogger<BiometricSudoVerifyHandler> _logger;
    private readonly IMemoryCache? _cache;
    private readonly IDistributedCache? _distributedCache;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BiometricSudoVerifyHandler"/> class.
    /// </summary>
    public BiometricSudoVerifyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IWebAuthnChallengeRepository challengeRepository,
        IIdentityUnitOfWork unitOfWork,
        IWebAuthnService webAuthnService,
        ISudoService sudoService,
        IAuditService auditService,
        ILogger<BiometricSudoVerifyHandler> logger,
        IMemoryCache? cache = null,
        IDistributedCache? distributedCache = null,
        ILocalizer? localizer = null
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _challengeRepository = challengeRepository;
        _unitOfWork = unitOfWork;
        _webAuthnService = webAuthnService;
        _sudoService = sudoService;
        _auditService = auditService;
        _logger = logger;
        _cache = cache;
        _distributedCache = distributedCache;
        _l = localizer;
    }

    /// <summary>
    /// Handles biometric sudo step-up verification.
    /// </summary>
    public async Task<Result<SudoVerifyResult>> Handle(
        BiometricSudoVerifyCommand request,
        CancellationToken ct
    )
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(
                ErrorCodes.Unauthorized,
                L("auth.notAuthenticated", "Authentication required")
            );

        if (!_currentUser.IsAdmin)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                L(
                    "sudo.biometricAdminAuthRequired",
                    "Administrator authentication is required for biometric Sudo verification."
                )
            );

        if (_currentUser.IsImpersonating)
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                L(
                    "sudo.biometricImpersonationForbidden",
                    "Biometric Sudo verification is forbidden while impersonating another administrator."
                )
            );

        var lockoutResult = await _sudoService.EnsureNotLockedOutAsync(adminId.Value, ct);
        if (lockoutResult.IsFailure)
            return lockoutResult.Error;

        // Atomically consume the challenge on the first verification attempt to block replay races.
        var consumedChallenge = await PasskeyChallengeStore.ConsumeAtomicallyAsync(
            _challengeRepository,
            request.ClientDataJsonBase64,
            "sudo",
            expectedAdminId: adminId.Value,
            challengeToken: request.ChallengeToken,
            _distributedCache,
            _cache,
            ct
        );

        if (consumedChallenge is null)
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                L(
                    "sudo.passkeyChallengeInvalid",
                    "No valid Sudo passkey challenge found. Please restart verification."
                )
            );

        if (
            !string.IsNullOrWhiteSpace(consumedChallenge.ChallengeToken)
            && !string.Equals(
                consumedChallenge.ChallengeToken,
                request.ChallengeToken,
                StringComparison.Ordinal
            )
        )
        {
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                L(
                    "sudo.challengeTokenMismatch",
                    "Challenge token verification failed. Please restart verification."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(consumedChallenge.OptionsJson))
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                L(
                    "sudo.passkeyChallengeInvalid",
                    "No valid Sudo passkey challenge found. Please restart verification."
                )
            );

        var passkey = await FindOwnedPasskeyAsync(request.CredentialIdBase64, ct);
        if (passkey is null || passkey.IsDeleted || passkey.AdminId != adminId.Value)
        {
            var failureResult = await _sudoService.RecordFailedAttemptAsync(
                adminId.Value,
                "passkey",
                ct
            );
            return failureResult.Error;
        }

        byte[]? userHandleBytes = string.IsNullOrWhiteSpace(request.UserHandleBase64)
            ? null
            : WebAuthnChallengeHelper.FromBase64Url(request.UserHandleBase64);

        var credentialIdBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.CredentialId);
        var publicKeyBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.PublicKey);
        if (credentialIdBytes.Length == 0 || publicKeyBytes.Length == 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                L(
                    "passkey.invalidStoredCredential",
                    "Invalid passkey credential format in storage."
                )
            );

        uint newSignCount;
        bool isBackedUp;
        try
        {
            var verified = await _webAuthnService.VerifyAssertionWithOptionsAsync(
                consumedChallenge.OptionsJson,
                credentialIdBytes,
                publicKeyBytes,
                passkey.SignatureCounter,
                request.AuthenticatorDataBase64,
                request.ClientDataJsonBase64,
                request.SignatureBase64,
                userHandle: userHandleBytes,
                isUserHandleOwner: (_, handle, _) =>
                    Task.FromResult(
                        handle is null
                            || handle.Length == 0
                            || (
                                passkey.UserHandle is { Length: > 0 }
                                    ? passkey.UserHandle.SequenceEqual(handle)
                                    : handle.Length == 16 && new Guid(handle) == adminId.Value
                            )
                    ),
                expectedOrigin: consumedChallenge.Origin,
                ct: ct
            );
            newSignCount = verified.NewSignCount;
            isBackedUp = verified.IsBackedUp;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Biometric sudo verification failed for admin {AdminId}",
                adminId.Value
            );

            var failureResult = await _sudoService.RecordFailedAttemptAsync(
                adminId.Value,
                "passkey",
                ct
            );
            return failureResult.Error;
        }

        passkey.SignatureCounter = newSignCount;
        passkey.IsBackedUp = isBackedUp;
        passkey.LastUsedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _sudoService.ResetFailedAttemptsAsync(adminId.Value, ct);

        SudoVerifyResponseDto ticket;
        try
        {
            ticket = await _sudoService.IssueElevationTicketAsync(adminId.Value, "passkey", ct);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(
                ex,
                "Biometric sudo elevation ticket issuance failed due to missing session context for admin {AdminId}",
                adminId.Value
            );
            return Error.Unauthorized(
                "Identity.SessionContextMissing",
                L(
                    "sudo.sessionContextMissing",
                    "Current authentication session lacks a valid 'sid' or 'jti' claim required to bind a Sudo ticket."
                )
            );
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.BiometricSudoVerified,
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId.Value,
                    PasskeyId = passkey.Id,
                    DeviceName = passkey.DeviceName,
                    ExpiresAt = ticket.ExpiresAtUtc,
                    MethodUsed = ticket.MethodUsed,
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
            SudoToken: ticket.SudoToken,
            ExpiresAt: ticket.ExpiresAtUtc,
            Verified: ticket.IsActive,
            ExpiresInSeconds: ticket.ExpiresInSeconds,
            MethodUsed: ticket.MethodUsed,
            MandatoryFactorPolicy: ticket.MandatoryFactorPolicy
        );
    }

    private async Task<Domain.Entities.AdminPasskey?> FindOwnedPasskeyAsync(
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
                return byB64Url;

            if (!string.Equals(b64Url, std, StringComparison.Ordinal))
            {
                var byStd = await _passkeyRepository.GetByCredentialIdAsync(std, ct);
                if (byStd is not null)
                    return byStd;
            }
        }

        return await _passkeyRepository.GetByCredentialIdAsync(credentialIdInput.Trim(), ct);
    }

    private string L(string key, string fallback) =>
        IdentityLocalizationFallback.Get(_l, key, fallback);
}
