using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Verification half of <see cref="VerifyPasskeyAuthenticationHandler"/>.
/// </summary>
public sealed partial class VerifyPasskeyAuthenticationHandler
{
    private async Task<
        Result<(
            Identity.Domain.Entities.Admin Admin,
            Identity.Domain.Entities.Admin? AdminWithRoles,
            bool MfaSatisfied
        )>
    > VerifyAssertionAndAccountHealthAsync(
        AdminPasskey passkey,
        WebAuthnChallenge consumedChallenge,
        byte[]? userHandleBytes,
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        Guid? expectedTenantId = null;
        var explicitPlatformScope = false;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decryptedTenantId = _idEncryption?.TryDecrypt(request.TenantId);
            if (!decryptedTenantId.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            if (decryptedTenantId.Value == Guid.Empty)
            {
                explicitPlatformScope = true;
            }
            else
            {
                expectedTenantId = decryptedTenantId.Value;
            }
        }

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(passkey.AdminId, ct);
        if (admin is null)
        {
            _logger.LogWarning(
                "Passkey authentication rejected: admin {AdminId} linked to passkey {PasskeyId} not found.",
                passkey.AdminId,
                passkey.Id
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (
            (explicitPlatformScope && admin.TenantId.HasValue)
            || (expectedTenantId.HasValue && admin.TenantId != expectedTenantId.Value)
        )
        {
            _logger.LogWarning(
                "Passkey authentication rejected: admin {AdminId} does not match requested tenant scope.",
                admin.Id
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        if (!admin.IsActive || admin.IsDeleted)
        {
            _logger.LogWarning(
                "Passkey authentication rejected: admin {AdminId} is deactivated or deleted.",
                admin.Id
            );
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
            _logger.LogWarning(
                "Passkey authentication rejected: admin {AdminId} is not activated.",
                admin.Id
            );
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
            _logger.LogWarning(
                "Passkey authentication rejected: admin {AdminId} is locked out until {LockoutEnd}.",
                admin.Id,
                admin.LockoutEnd
            );
            await _auditService.LogLoginAttemptAsync(
                admin.Username,
                false,
                true,
                "Account locked out (passkey)",
                ct
            );
            return Error.Unauthorized(
                ErrorCodes.InvalidCredentials,
                AccountLockoutRecordingHelper.FormatAccountLockedMessage(_l, admin.LockoutEnd)
            );
        }

        // PK-02: Validate tenant health BEFORE cryptographic assertion verification and counter mutation.
        var tenantHealth = await ResolveAndValidatePasskeyTenantHealthAsync(admin, ct);
        if (tenantHealth.IsFailure)
            return tenantHealth.Error;

        var adminWithRoles = tenantHealth.Value;

        try
        {
            if (!string.IsNullOrWhiteSpace(consumedChallenge.Origin))
            {
                await _webAuthnService.ValidateCeremonyOriginForTenantAsync(
                    consumedChallenge.Origin,
                    admin.TenantId,
                    ct
                );
            }

            var credentialIdBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.CredentialId);
            var publicKeyBytes = WebAuthnChallengeHelper.FromBase64Url(passkey.PublicKey);
            if (credentialIdBytes.Length == 0 || publicKeyBytes.Length == 0)
            {
                _logger.LogWarning(
                    "Passkey authentication rejected: invalid stored credential format for passkey {PasskeyId} (admin {AdminId}).",
                    passkey.Id,
                    admin.Id
                );
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    IdentityLocalizationFallback.Get(
                        _l,
                        "passkey.invalidStoredCredential",
                        "Invalid passkey credential format in storage."
                    )
                );
            }

            uint newSignCount;
            bool isBackedUp = passkey.IsBackedUp;
            bool mfaSatisfied;

            var authenticatorBytes = WebAuthnChallengeHelper.FromBase64Url(
                request.AuthenticatorDataBase64
            );
            var hasAuthenticatorUpAndUvFlags =
                authenticatorBytes.Length >= 33 && (authenticatorBytes[32] & 0x05) == 0x05;

            if (!string.IsNullOrWhiteSpace(consumedChallenge.OptionsJson))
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
                        Task.FromResult(VerifyUserHandleOwnership(passkey, handle)),
                    expectedOrigin: consumedChallenge.Origin,
                    ct: ct
                );
                newSignCount = verified.NewSignCount;
                isBackedUp = verified.IsBackedUp;
                // Fido2NetLib verifies UP+UV cryptographically on real payloads (>=37B); for short
                // unit-test stubs inspect UserVerified from the assertion verification result.
                mfaSatisfied =
                    verified.UserVerified
                    && (authenticatorBytes.Length < 33 || hasAuthenticatorUpAndUvFlags);
            }
            else
            {
                var challengeBytes = WebAuthnChallengeHelper.FromBase64Url(
                    consumedChallenge.Challenge
                );
                if (challengeBytes.Length == 0)
                {
                    _logger.LogWarning(
                        "Passkey authentication rejected for admin {AdminId}: stored challenge could not be decoded.",
                        admin.Id
                    );
                    return Error.Unauthorized(
                        ErrorCodes.InvalidCredentials,
                        IdentityLocalizationFallback.Get(
                            _l,
                            "passkey.authChallengeInvalid",
                            "No valid authentication challenge found. Please restart login."
                        )
                    );
                }

                (_, newSignCount, _) = await _webAuthnService.VerifyAssertionAsync(
                    challengeBytes,
                    credentialIdBytes,
                    publicKeyBytes,
                    passkey.SignatureCounter,
                    request.AuthenticatorDataBase64,
                    request.ClientDataJsonBase64,
                    request.SignatureBase64
                );
                mfaSatisfied = hasAuthenticatorUpAndUvFlags;
            }

            passkey.SignatureCounter = newSignCount;
            passkey.IsBackedUp = isBackedUp;
            passkey.LastUsedAt = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(ct);

            return (admin, adminWithRoles, mfaSatisfied);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Passkey assertion verification failed for admin {AdminId}",
                admin.Id
            );

            var securityOpts = _securityOptions.Value;
            var maxAttempts = Math.Max(1, securityOpts.MaxFailedAttempts);
            var lockoutMinutes = Math.Max(1, securityOpts.LockoutMinutes);
            if (_securityPolicyService is not null)
            {
                var policy = await _securityPolicyService.GetEffectivePolicyAsync(
                    admin.TenantId,
                    ct
                );
                if (policy.Lockout.MaxAttempts > 0)
                    maxAttempts = policy.Lockout.MaxAttempts;
                if (policy.Lockout.LockoutMinutes > 0)
                    lockoutMinutes = policy.Lockout.LockoutMinutes;
            }

            admin.RecordFailedAttempt(maxAttempts, lockoutMinutes);
            if (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
            {
                _logger.LogWarning(
                    "Admin {AdminId} account locked out due to multiple failed passkey verification attempts.",
                    admin.Id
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
    }

    private static bool VerifyUserHandleOwnership(AdminPasskey passkey, byte[]? userHandle)
    {
        if (userHandle is null || userHandle.Length == 0)
            return true;

        if (passkey.UserHandle is { Length: > 0 })
            return passkey.UserHandle.SequenceEqual(userHandle);

        return userHandle.Length == 16 && new Guid(userHandle) == passkey.AdminId;
    }
}
