using System.Security.Cryptography;
using System.Text;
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
/// Activates an invited administrator account by validating password policy, enforcing
/// failed-attempt throttling, atomically consuming the single-use setup token, updating profile
/// fields, recording password history, and publishing activation audit/email notifications.
/// </summary>
public sealed partial class ActivateAccountCommandHandler
    : IRequestHandler<ActivateAccountCommand, Result<ActivateAccountResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly IImageService? _imageService;
    private readonly IMediaFileRegistrar? _mediaFileRegistrar;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="ActivateAccountCommandHandler"/> class.
    /// </summary>
    public ActivateAccountCommandHandler(
        IAdminRepository adminRepository,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        ISetupAccountCustomFieldService? customFieldService = null,
        IImageService? imageService = null,
        IMediaFileRegistrar? mediaFileRegistrar = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _adminRepository = adminRepository;
        _passwordMutationService = passwordMutationService;
        _unitOfWork = unitOfWork;
        _customFieldService = customFieldService;
        _imageService = imageService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the activate account operation with standardized 422 validation failures and
    /// atomic setup token consumption only after all validations succeed.
    /// </summary>
    public async Task<Result<ActivateAccountResult>> Handle(
        ActivateAccountCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, "Invalid setup link");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return Error.Validation(ErrorCodes.Required, "Password is required");
        }

        if (request.Password != request.ConfirmPassword)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "Passwords do not match");
        }

        var tokenHash = HashToken(request.Token);
        var admin = await _adminRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (
            admin == null
            || admin.IsDeleted
            || !admin.IsActive
            || admin.AccountSetupTokenFailedAttempts >= PasswordResetToken.MaxVerificationAttempts
        )
        {
            return Error.Validation(
                ErrorCodes.OtpInvalidOrExpired,
                "Invalid or expired setup link"
            );
        }

        if (
            (
                admin.Tenant is not null
                && (!admin.Tenant.IsActive || admin.Tenant.IsDeleted || admin.Tenant.IsSuspended)
            )
            || (
                admin.TenantId.HasValue
                && _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(admin.TenantId.Value, ct)
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Organization is inactive or suspended. Please contact support."
            );
        }

        if (admin.IsAccountActivated)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, "Account already activated");
        }

        if (
            admin.AccountSetupTokenExpiry.HasValue
            && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return Error.Validation(
                ErrorCodes.OtpInvalidOrExpired,
                "Setup link has expired. Please contact your administrator to resend the invitation."
            );
        }

        var recipientEmail = admin.Email;
        var displayName = !string.IsNullOrWhiteSpace(request.FirstName)
            ? request.FirstName.Trim()
            : (admin.FirstName ?? admin.Username);
        var username = admin.Username;
        var tenantName = admin.Tenant?.Name ?? "";
        var auditDetail = JsonSerializer.Serialize(
            new
            {
                AdminId = admin.Id,
                Username = username,
                Action = "AccountActivated",
            }
        );

        // Validate policy & history BEFORE saving custom fields/images or consuming setup token (HTTP 422 preserves token).
        var validationContext = new PasswordValidationContext(
            TenantId: admin.TenantId,
            Email: admin.Email,
            Username: admin.Username,
            FirstName: request.FirstName ?? admin.FirstName,
            LastName: request.LastName ?? admin.LastName,
            TenantName: admin.Tenant?.Name,
            TenantCode: admin.Tenant?.Code
        );
        var validationResult = await _passwordMutationService.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            admin.PasswordHash,
            request.Password,
            admin.TenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (validationResult.IsFailure)
        {
            await _adminRepository.TryIncrementSetupTokenFailedAttemptsAsync(admin.Id, 5, ct);
            return validationResult.Error;
        }

        var mutationOptions = new PasswordMutationOptions(
            Kind: PasswordMutationKind.AccountActivation,
            RevokeAllSessions: false,
            MarkRevocationCache: true,
            ClearMustChangePassword: true,
            UnlockAccount: true,
            CommitUnitOfWork: false,
            SendNotificationEmail: true,
            RecordHistory: true,
            ValidationContext: validationContext,
            AuditDetailJson: auditDetail
        );

        var incrementFailedAttemptsOnRollback = false;
        var now = DateTime.UtcNow;
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async txCt =>
            {
                if (
                    !await _adminRepository.TryConsumeSetupTokenAsync(
                        admin.Id,
                        tokenHash,
                        now,
                        txCt
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.OtpInvalidOrExpired,
                        "Invalid or expired setup link"
                    );
                }

                var mutationResult = await _passwordMutationService.MutateAdminPasswordAsync(
                    admin,
                    request.Password,
                    mutationOptions,
                    txCt
                );
                if (mutationResult.IsFailure)
                {
                    return mutationResult.Error;
                }

                if (request.CustomFieldValues is { Count: > 0 } && _customFieldService != null)
                {
                    var customFieldResult = await _customFieldService.SaveFieldsFromSetupAsync(
                        "identity.admin",
                        admin.Id,
                        admin.TenantId,
                        request.CustomFieldValues,
                        txCt
                    );
                    if (!customFieldResult.IsSuccess)
                    {
                        incrementFailedAttemptsOnRollback = true;
                        return customFieldResult.Error;
                    }
                }

                await ApplyProfileImageAsync(admin, request.ProfileImageUrl, txCt);

                admin.IsAccountActivated = true;
                admin.AccountSetupTokenHash = null;
                admin.AccountSetupTokenExpiry = null;
                admin.AccountSetupTokenFailedAttempts = 0;

                if (!string.IsNullOrWhiteSpace(request.FirstName))
                {
                    admin.FirstName = request.FirstName.Trim();
                }

                if (request.LastName != null)
                {
                    admin.LastName = request.LastName.Trim();
                }

                if (request.PhoneNumber != null)
                {
                    admin.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
                        ? null
                        : request.PhoneNumber.Trim();
                }

                await _unitOfWork.SaveChangesAsync(txCt);
                return Result.Success();
            },
            ct
        );
        if (txResult.IsFailure)
        {
            if (incrementFailedAttemptsOnRollback)
            {
                await _adminRepository.TryIncrementSetupTokenFailedAttemptsAsync(
                    admin.Id,
                    PasswordResetToken.MaxVerificationAttempts,
                    ct
                );
            }

            return txResult.Error;
        }

        await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.Admin,
            admin.Id,
            recipientEmail,
            displayName,
            username,
            PasswordMutationKind.AccountActivation,
            markRevocationCache: true,
            sendNotificationEmail: true,
            auditDetailJson: auditDetail,
            ct
        );

        return new ActivateAccountResult(
            Success: true,
            AdminUsername: username,
            TenantName: tenantName
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
