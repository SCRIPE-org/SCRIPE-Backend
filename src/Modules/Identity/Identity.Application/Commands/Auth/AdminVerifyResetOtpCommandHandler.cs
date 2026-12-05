using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies an OTP code or magic-link reset token during admin password reset, returning
/// authorized workspaces (scoped when recovery was tenant-scoped), strict effective password
/// policy, and a single-use reset grant token bound to the backing OTP or magic-link credential.
/// </summary>
public sealed class AdminVerifyResetOtpCommandHandler
    : IRequestHandler<AdminVerifyResetOtpCommand, Result<AdminVerifyOtpResponse>>
{
    private readonly IOtpService _otpService;
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminVerifyResetOtpCommandHandler"/> class.
    /// </summary>
    public AdminVerifyResetOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="AdminVerifyResetOtpCommand"/> by validating the OTP or magic-link token,
    /// scoping authorized workspaces, and minting a short-lived single-use reset grant token.
    /// </summary>
    public async Task<Result<AdminVerifyOtpResponse>> Handle(
        AdminVerifyResetOtpCommand request,
        CancellationToken ct
    )
    {
        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);
        var method = PasswordRecoveryHelpers.ResolveMethod(request.Method, request.Code);
        var eligibleAdmins = (
            await _adminRepository.FindByEmailAcrossTenantsAsync(normalizedEmail, ct)
        )
            .Where(PasswordRecoveryHelpers.IsEligibleAdmin)
            .ToList();

        Guid? sourceCredentialId;
        Guid? targetAdminId = null;
        IReadOnlyList<Domain.Entities.Admin> authorizedAdmins;
        var now = DateTime.UtcNow;

        if (method == PasswordResetToken.PurposeMagicLink)
        {
            var tokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(request.Code);
            var resetToken = await _passwordResetTokenRepository.FindByEmailAndTokenHashAsync(
                normalizedEmail,
                tokenHash,
                PasswordResetToken.PurposeMagicLink,
                ct
            );

            if (resetToken is null || !resetToken.IsCurrentlyValid(now))
            {
                if (resetToken is not null && !resetToken.IsConsumed)
                {
                    await _passwordResetTokenRepository.TryIncrementFailedAttemptsAsync(
                        resetToken.Id,
                        PasswordResetToken.MaxVerificationAttempts,
                        ct
                    );
                }

                return Result.Failure<AdminVerifyOtpResponse>(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }

            var allowedIds = PasswordRecoveryHelpers.DeserializeAllowedTenantIds(
                resetToken.AllowedTenantIdsJson
            );
            authorizedAdmins = eligibleAdmins
                .Where(a =>
                    allowedIds.Contains(a.TenantId ?? Guid.Empty)
                    && (
                        !resetToken.TargetAdminId.HasValue || a.Id == resetToken.TargetAdminId.Value
                    )
                )
                .ToList();
            if (authorizedAdmins.Count == 0)
            {
                await _passwordResetTokenRepository.TryIncrementFailedAttemptsAsync(
                    resetToken.Id,
                    PasswordResetToken.MaxVerificationAttempts,
                    ct
                );
                return Result.Failure<AdminVerifyOtpResponse>(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }

            sourceCredentialId = resetToken.Id;
            targetAdminId = resetToken.TargetAdminId;
        }
        else
        {
            var otpResult = await _otpService.PeekOtpAsync(
                normalizedEmail,
                request.Code,
                OtpPurpose.PasswordReset,
                ct
            );
            if (otpResult is null || !otpResult.IsValid || eligibleAdmins.Count == 0)
            {
                return Result.Failure<AdminVerifyOtpResponse>(
                    Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"])
                );
            }

            authorizedAdmins = eligibleAdmins;
            sourceCredentialId = otpResult.OtpId;

            if (otpResult.OtpId is Guid otpId)
            {
                var scopeHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(otpId.ToString("N"));
                var scopeToken = await _passwordResetTokenRepository.FindByEmailAndTokenHashAsync(
                    normalizedEmail,
                    scopeHash,
                    PasswordRecoveryHelpers.PurposeOtpScope,
                    ct
                );
                if (scopeToken is not null)
                {
                    if (!scopeToken.IsCurrentlyValid(now))
                    {
                        return Result.Failure<AdminVerifyOtpResponse>(
                            Error.Validation(
                                ErrorCodes.OtpInvalidOrExpired,
                                _l["otp.invalidOrExpired"]
                            )
                        );
                    }

                    var scopedAllowedIds = PasswordRecoveryHelpers.DeserializeAllowedTenantIds(
                        scopeToken.AllowedTenantIdsJson
                    );
                    authorizedAdmins = eligibleAdmins
                        .Where(a => scopedAllowedIds.Contains(a.TenantId ?? Guid.Empty))
                        .ToList();
                    if (authorizedAdmins.Count == 0)
                    {
                        return Result.Failure<AdminVerifyOtpResponse>(
                            Error.Validation(
                                ErrorCodes.OtpInvalidOrExpired,
                                _l["otp.invalidOrExpired"]
                            )
                        );
                    }
                }
            }
        }

        // PWD-03: Exclude workspaces enforcing SsoOnly from local password reset completion.
        var hybridAuthorizedAdmins = new List<Domain.Entities.Admin>(authorizedAdmins.Count);
        foreach (var candidate in authorizedAdmins)
        {
            if (
                !await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                    candidate.Tenant,
                    candidate.TenantId,
                    _securityPolicyService,
                    _tenantRepository,
                    ct
                )
            )
            {
                hybridAuthorizedAdmins.Add(candidate);
            }
        }
        if (hybridAuthorizedAdmins.Count == 0)
        {
            return Result.Failure<AdminVerifyOtpResponse>(
                Error.Forbidden(
                    TenantSsoPolicyHelper.SsoRequiredErrorCode,
                    "Single Sign-On (SSO) is required for this workspace. Local password recovery is disabled."
                )
            );
        }
        authorizedAdmins = hybridAuthorizedAdmins;

        var workspaces = authorizedAdmins
            .Select(admin => new WorkspaceChoiceDto(
                TenantId: admin.TenantId.HasValue
                    ? _idEncryption.Encrypt(admin.TenantId.Value)
                    : _idEncryption.Encrypt(Guid.Empty),
                TenantCode: admin.Tenant?.Code ?? "platform",
                TenantName: admin.Tenant?.Name ?? "Platform Admin",
                LogoUrl: admin.Tenant?.Settings?.LogoUrl,
                IsPlatformAdmin: !admin.TenantId.HasValue,
                IsActivated: admin.IsAccountActivated,
                IsDisabled: false,
                DisabledReason: null
            ))
            .ToList();

        var distinctTenantIds = authorizedAdmins.Select(a => a.TenantId).Distinct().ToList();
        var passwordPolicies = new List<PasswordPolicyDto>(distinctTenantIds.Count);
        foreach (var tid in distinctTenantIds)
        {
            passwordPolicies.Add(await _securityPolicyService.GetPasswordPolicyAsync(tid, ct));
        }

        var effectivePolicy = PasswordRecoveryHelpers.MergeStrictPasswordPolicy(passwordPolicies);
        var effectiveVerification = await _securityPolicyService.GetEffectivePolicyAsync(
            distinctTenantIds.Count == 1 ? distinctTenantIds[0] : null,
            ct
        );
        var grantTtlMinutes = Math.Clamp(
            effectiveVerification.Verification.PasswordResetExpirationMinutes,
            5,
            30
        );

        var rawGrantToken = PasswordRecoveryHelpers.GenerateUrlSafeToken();
        var grantToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = normalizedEmail,
            TokenHash = PasswordRecoveryHelpers.ComputeLowerSha256Hex(rawGrantToken),
            Purpose = PasswordResetToken.PurposeResetGrant,
            ScopedTenantId =
                distinctTenantIds.Count == 1 && distinctTenantIds[0].HasValue
                    ? distinctTenantIds[0]
                    : null,
            AllowedTenantIdsJson = PasswordRecoveryHelpers.SerializeAllowedTenantIds(
                authorizedAdmins.Select(a => a.TenantId)
            ),
            SourceCredentialId = sourceCredentialId,
            TargetAdminId = targetAdminId,
            ExpiresAt = now.AddMinutes(grantTtlMinutes),
        };

        await _passwordResetTokenRepository.AddAsync(grantToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new AdminVerifyOtpResponse(
                IsValid: true,
                Workspaces: workspaces,
                PasswordPolicy: effectivePolicy,
                ResetGrantToken: rawGrantToken
            )
        );
    }
}
