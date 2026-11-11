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
/// Verify passkey authentication — validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
/// </summary>
public sealed class VerifyPasskeyAuthenticationHandler(
    IAdminRepository _adminRepository,
    IRefreshTokenRepository _refreshTokenRepository,
    IAdminPasskeyRepository _passkeyRepository,
    IWebAuthnChallengeRepository _challengeRepository,
    IIdentityUnitOfWork _unitOfWork,
    IWebAuthnService _webAuthnService,
    IJwtService _jwtService,
    IAdminSecurityService _adminSecurityService,
    IAdminPermissionCache _permissionCache,
    ISubscriptionStatusProvider _subscriptionStatusProvider,
    IAuditService _auditService,
    IMapper _mapper,
    ILocalizer _l,
    ILogger<VerifyPasskeyAuthenticationHandler> _logger,
    IOptions<SecurityOptions> _securityOptions,
    IMemoryCache? _cache = null
) : IRequestHandler<VerifyPasskeyAuthenticationCommand, Result<TokenResponse>>
{
    public async Task<Result<TokenResponse>> Handle(
        VerifyPasskeyAuthenticationCommand request,
        CancellationToken ct
    )
    {
        var passkey = await _passkeyRepository.GetByCredentialIdAsync(
            request.CredentialIdBase64,
            ct
        );
        if (passkey is null)
        {
            await _auditService.LogLoginAttemptAsync(
                "passkey",
                false,
                true,
                "Unknown credential ID",
                ct
            );
            return Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"]);
        }

        Guid adminId;
        if (!string.IsNullOrEmpty(request.UserHandleBase64))
        {
            try
            {
                var userHandleBytes = Convert.FromBase64String(request.UserHandleBase64);
                adminId = new Guid(userHandleBytes);
            }
            catch
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }

            if (passkey.AdminId != adminId)
            {
                return Error.Unauthorized(
                    ErrorCodes.InvalidCredentials,
                    _l["auth.invalidCredentials"]
                );
            }
        }
        else
        {
            adminId = passkey.AdminId;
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

        if (admin.IsTwoFactorEnabled)
        {
            await _unitOfWork.SaveChangesAsync(ct);
            return new TokenResponse(
                AccessToken: null!,
                RefreshToken: null!,
                ExpiresAt: DateTime.MinValue,
                Requires2FA: true
            );
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(admin.Id, ct);
        if (adminWithRoles is null)
            return Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"));

        var tokenData = _adminSecurityService.ExtractTokenData(adminWithRoles);

        _permissionCache.PrimeCache(
            admin.Id,
            tokenData.Roles,
            tokenData.Permissions,
            tokenData.RestrictedFields,
            tokenData.PermissionScopes,
            tokenData.IsSystemProtectedAdmin
        );

        var accessToken = _jwtService.GenerateAdminToken(
            admin.Id,
            admin.Username,
            tokenData.TenantId,
            tokenData.HierarchyPath,
            admin.MustChangePassword
        );
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
        };
        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        admin.LastLoginAt = DateTime.UtcNow;
        admin.FailedLoginAttempts = 0;
        admin.LockoutEnd = null;
        await _unitOfWork.SaveChangesAsync(ct);

        _ = _auditService
            .LogLoginAttemptAsync(
                admin.Username,
                true,
                true,
                "Passkey (AAL2+)",
                CancellationToken.None
            )
            .ContinueWith(
                t =>
                    _logger.LogWarning(
                        t.Exception,
                        "Audit log failed for passkey login: {Username}",
                        admin.Username
                    ),
                TaskContinuationOptions.OnlyOnFaulted
            );

        string? subscriptionStatus = null;
        string? gracePhase = null;
        string? editionName = null;

        if (admin.TenantId.HasValue)
        {
            var subInfo = await _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(
                admin.TenantId.Value,
                ct
            );
            if (subInfo != null)
            {
                subscriptionStatus = subInfo.Status;
                gracePhase = subInfo.GracePhase;
                editionName = subInfo.EditionName;
            }
        }

        var userProfile = _mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
            adminWithRoles
        );

        _logger.LogInformation("Admin {AdminId} logged in via passkey (AAL2+)", admin.Id);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1),
            MustChangePassword: admin.MustChangePassword,
            SubscriptionStatus: subscriptionStatus,
            GracePhase: gracePhase,
            EditionName: editionName,
            UserProfile: userProfile
        );
    }
}
