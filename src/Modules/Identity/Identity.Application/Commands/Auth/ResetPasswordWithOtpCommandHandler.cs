using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Completes a customer account password reset using an email OTP code within the resolved active tenant scope.
/// Validates complexity, history, and breached-password policy BEFORE consuming the OTP so
/// HTTP 422 failures never burn a valid OTP, then atomically consumes the OTP and mutates the
/// customer account password inside a single transaction, revokes active sessions, and notifies.
/// </summary>
public sealed class ResetPasswordWithOtpCommandHandler
    : IRequestHandler<ResetPasswordWithOtpCommand, Result>
{
    private readonly IOtpService _otpService;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;
    private readonly ISecurityPolicyService? _securityPolicyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetPasswordWithOtpCommandHandler"/> class.
    /// </summary>
    public ResetPasswordWithOtpCommandHandler(
        IOtpService otpService,
        ICustomerAccountRepository customerAccountRepository,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null,
        ISecurityPolicyService? securityPolicyService = null
    )
    {
        _otpService = otpService;
        _customerAccountRepository = customerAccountRepository;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
        _securityPolicyService = securityPolicyService;
    }

    /// <summary>
    /// Handles <see cref="ResetPasswordWithOtpCommand"/>.
    /// </summary>
    public async Task<Result> Handle(ResetPasswordWithOtpCommand request, CancellationToken ct)
    {
        var (invalidScope, activeTenantId) =
            await CustomerAccountAmbientTenantResolver.ResolveAsync(
                request.TenantId,
                request.TenantCode,
                _currentUser,
                _idEncryption,
                _tenantRepository,
                ct
            );
        if (invalidScope)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        var normalizedEmail = PasswordRecoveryHelpers.NormalizeEmail(request.Email);

        // Peek first so wrong codes count attempts while valid codes are NOT consumed on HTTP 422.
        var peekResult = await _otpService.PeekOtpAsync(
            normalizedEmail,
            request.Code,
            OtpPurpose.PasswordReset,
            ct
        );
        if (!peekResult.IsValid || !peekResult.OtpId.HasValue)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        var customerAccount = await _customerAccountRepository.GetByEmailForPasswordResetAsync(
            normalizedEmail,
            activeTenantId,
            ct
        );
        if (
            customerAccount is null
            || !PasswordRecoveryHelpers.IsEligibleCustomerAccount(customerAccount)
            || !await CustomerAccountAmbientTenantResolver.IsEligibleForVerificationAsync(
                customerAccount,
                _tenantRepository,
                ct
            )
        )
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, _l["otp.invalidOrExpired"]);
        }

        if (
            await TenantSsoPolicyHelper.IsSsoOnlyTenantAsync(
                customerAccount.Tenant,
                customerAccount.TenantId,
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

        var context = new PasswordValidationContext(
            TenantId: customerAccount.TenantId,
            Email: normalizedEmail,
            Username: customerAccount.Username,
            FirstName: customerAccount.FirstName,
            LastName: customerAccount.LastName,
            TenantName: customerAccount.Tenant?.Name,
            TenantCode: customerAccount.Tenant?.Code
        );

        var candidateCheck = await _passwordMutationService.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.CustomerAccount,
            customerAccount.Id,
            customerAccount.PasswordHash,
            request.NewPassword,
            customerAccount.TenantId,
            context,
            checkCurrentAndHistory: true,
            ct
        );
        if (candidateCheck.IsFailure)
        {
            return candidateCheck.Error;
        }

        var otpId = peekResult.OtpId.Value;
        var auditDetail = JsonSerializer.Serialize(
            new
            {
                CustomerAccountId = customerAccount.Id,
                TenantId = customerAccount.TenantId,
                Method = "otp",
            }
        );
        var displayName = customerAccount.FirstName ?? customerAccount.Username;
        var username = customerAccount.Username;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async txCt =>
            {
                if (
                    !await _otpService.ConsumeByIdAsync(
                        otpId,
                        normalizedEmail,
                        OtpPurpose.PasswordReset,
                        request.Code,
                        txCt
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.OtpInvalidOrExpired,
                        _l["otp.invalidOrExpired"]
                    );
                }

                var mutationResult =
                    await _passwordMutationService.MutateCustomerAccountPasswordAsync(
                        customerAccount,
                        request.NewPassword,
                        new PasswordMutationOptions(
                            Kind: PasswordMutationKind.PasswordResetOtp,
                            RevokeAllSessions: true,
                            MarkRevocationCache: false,
                            ClearMustChangePassword: true,
                            UnlockAccount: true,
                            CommitUnitOfWork: false,
                            SendNotificationEmail: false,
                            RecordHistory: true,
                            ValidationContext: context,
                            AuditDetailJson: auditDetail
                        ),
                        txCt
                    );
                if (mutationResult.IsFailure)
                {
                    return mutationResult.Error;
                }

                await _unitOfWork.SaveChangesAsync(txCt);
                return Result.Success();
            },
            ct
        );
        if (txResult.IsFailure)
        {
            return txResult.Error;
        }

        await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.CustomerAccount,
            customerAccount.Id,
            normalizedEmail,
            displayName,
            username,
            PasswordMutationKind.PasswordResetOtp,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct
        );
        await _otpService.InvalidateAllOtpsAsync(normalizedEmail, OtpPurpose.PasswordReset, ct);

        return Result.Success();
    }
}
