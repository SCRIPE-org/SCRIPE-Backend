using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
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
        ILocalizer localizer
    )
    {
        _otpService = otpService;
        _adminRepository = adminRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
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

        var permittedAdmins = credentialResult.AllowedTenantIds is not null
            ? eligibleAdmins
                .Where(a => credentialResult.AllowedTenantIds.Contains(a.TenantId ?? Guid.Empty))
                .ToList()
            : eligibleAdmins;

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

                if (credential.TokenEntity is not null)
                {
                    if (
                        !await _passwordResetTokenRepository.TryConsumeAsync(
                            credential.TokenEntity.Id,
                            now,
                            txCt
                        )
                    )
                    {
                        return Error.Validation(
                            ErrorCodes.OtpInvalidOrExpired,
                            _l["otp.invalidOrExpired"]
                        );
                    }

                    if (
                        credential.TokenEntity.Purpose == PasswordResetToken.PurposeResetGrant
                        && credential.TokenEntity.SourceCredentialId is Guid sourceId
                    )
                    {
                        var consumedMagicSource =
                            await _passwordResetTokenRepository.TryConsumeAsync(
                                sourceId,
                                now,
                                txCt
                            );
                        if (consumedMagicSource)
                        {
                            mutationKind = PasswordMutationKind.PasswordResetMagicLink;
                        }
                        else
                        {
                            var consumedOtpSource = await _otpService.ConsumeByIdAsync(
                                sourceId,
                                normalizedEmail,
                                OtpPurpose.PasswordReset,
                                expectedCode: null,
                                txCt
                            );
                            if (!consumedOtpSource)
                            {
                                return Error.Validation(
                                    ErrorCodes.OtpInvalidOrExpired,
                                    _l["otp.invalidOrExpired"]
                                );
                            }

                            mutationKind = PasswordMutationKind.PasswordResetOtp;
                        }
                    }
                }
                else
                {
                    if (
                        !credential.OtpId.HasValue
                        || !await _otpService.ConsumeByIdAsync(
                            credential.OtpId.Value,
                            normalizedEmail,
                            OtpPurpose.PasswordReset,
                            code,
                            txCt
                        )
                    )
                    {
                        return Error.Validation(
                            ErrorCodes.OtpInvalidOrExpired,
                            _l["otp.invalidOrExpired"]
                        );
                    }
                }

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
