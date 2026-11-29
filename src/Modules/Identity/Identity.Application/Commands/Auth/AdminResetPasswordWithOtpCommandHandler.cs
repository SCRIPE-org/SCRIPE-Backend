using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Completes administrator password reset using a verified OTP code, magic-link token, or
/// single-use reset grant token. Validates password complexity, history, and breached-password
/// rules BEFORE consuming any credential so HTTP 422 responses never burn valid tokens/OTPs,
/// consumes both grants and backing OTP/magic-link credentials inside a single atomic transaction,
/// revokes all sessions, and never issues an automatic login session.
/// </summary>
public sealed partial class AdminResetPasswordWithOtpCommandHandler
    : IRequestHandler<AdminResetPasswordWithOtpCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ISecurityPolicyService? _securityPolicyService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminResetPasswordWithOtpCommandHandler"/> class.
    /// </summary>
    public AdminResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        IAdminRepository adminRepository,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ISecurityPolicyService? securityPolicyService = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _securityPolicyService = securityPolicyService;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="AdminResetPasswordWithOtpCommand"/>.
    /// </summary>
    public async Task<Result> Handle(AdminResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);
        var now = DateTime.UtcNow;

        var credentialResult = await ValidateCredentialAsync(request, normalizedEmail, now, ct);
        if (!credentialResult.IsValid)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        var eligibleAdmins = (
            await _adminRepository.GetAllByEmailForPasswordResetAsync(normalizedEmail, ct)
        )
            .Where(PasswordRecoveryHelpers.IsEligibleAdmin)
            .ToList();

        if (eligibleAdmins.Count == 0)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        var targetAdminId = credentialResult.TokenEntity?.TargetAdminId;
        var permittedAdmins = eligibleAdmins
            .Where(a =>
                (
                    credentialResult.AllowedTenantIds is null
                    || credentialResult.AllowedTenantIds.Contains(a.TenantId ?? Guid.Empty)
                )
                && (!targetAdminId.HasValue || a.Id == targetAdminId.Value)
            )
            .ToList();

        if (permittedAdmins.Count == 0)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        var selectionResult = SelectWorkspaces(permittedAdmins, request.TenantIds);
        if (selectionResult.IsFailure)
        {
            return selectionResult.Error;
        }

        var adminsToReset = selectionResult.Value;

        // PWD-03: Block password recovery completion on workspaces enforcing SsoOnly.
        foreach (var admin in adminsToReset)
        {
            if (
                await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                    admin.Tenant,
                    admin.TenantId,
                    _securityPolicyService,
                    _tenantRepository,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    TenantSsoPolicyHelper.SsoRequiredErrorCode,
                    "Single Sign-On (SSO) is required for this workspace. Local password recovery is disabled."
                );
            }
        }

        // Validate complexity, breached list, personal info & history BEFORE consuming credential.
        foreach (var admin in adminsToReset)
        {
            var candidateCheck = await _passwordMutationService.ValidatePasswordCandidateAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                admin.PasswordHash,
                request.NewPassword,
                admin.TenantId,
                BuildValidationContext(admin),
                checkCurrentAndHistory: true,
                ct
            );
            if (candidateCheck.IsFailure)
            {
                return candidateCheck.Error;
            }
        }

        var txResult = await ConsumeAndPersistAsync(
            normalizedEmail,
            request.Code,
            request.NewPassword,
            credentialResult,
            adminsToReset,
            now,
            ct
        );
        if (txResult.IsFailure)
        {
            return txResult.Error;
        }

        var effectiveKind = txResult.Value;
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordResetToken.PurposeMagicLink,
            now,
            ct: ct
        );
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordResetToken.PurposeResetGrant,
            now,
            ct: ct
        );
        await _passwordResetTokenRepository.InvalidateActiveByEmailAsync(
            normalizedEmail,
            PasswordRecoveryHelpers.PurposeOtpScope,
            now,
            ct: ct
        );
        await _otpService.InvalidateAllOtpsAsync(normalizedEmail, OtpPurpose.PasswordReset, ct);

        for (var i = 0; i < adminsToReset.Count; i++)
        {
            var admin = adminsToReset[i];
            var auditDetail = JsonSerializer.Serialize(
                new
                {
                    AdminId = admin.Id,
                    TenantId = admin.TenantId,
                    WorkspaceCount = adminsToReset.Count,
                    Kind = effectiveKind.ToString(),
                }
            );
            await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
                PasswordPrincipalType.Admin,
                admin.Id,
                normalizedEmail,
                admin.FirstName ?? admin.Username,
                admin.Username,
                effectiveKind,
                markRevocationCache: true,
                sendNotificationEmail: i == 0,
                auditDetailJson: auditDetail,
                ct
            );
        }

        return Result.Success();
    }

    private Task<Result<PasswordMutationKind>> ConsumeAndPersistAsync(
        string normalizedEmail,
        string code,
        string newPassword,
        CredentialCheckResult credential,
        IReadOnlyList<Domain.Entities.Admin> adminsToReset,
        DateTime now,
        CancellationToken ct
    ) =>
        _unitOfWork.ExecuteInTransactionAsync<Result<PasswordMutationKind>>(
            async txCt =>
            {
                var mutationKind = credential.UsingOtpCredential
                    ? PasswordMutationKind.PasswordResetOtp
                    : PasswordMutationKind.PasswordResetMagicLink;

                var consumeResult = await ConsumeCredentialTransactionalAsync(
                    credential,
                    normalizedEmail,
                    code,
                    now,
                    mutationKind,
                    txCt
                );
                if (consumeResult.IsFailure)
                {
                    return consumeResult.Error;
                }

                mutationKind = consumeResult.Value;

                var mutateResult = await MutateSelectedAdminsAsync(
                    adminsToReset,
                    newPassword,
                    mutationKind,
                    txCt
                );
                if (mutateResult.IsFailure)
                {
                    return mutateResult.Error;
                }

                await _unitOfWork.SaveChangesAsync(txCt);
                return Result.Success(mutationKind);
            },
            ct
        );
}
