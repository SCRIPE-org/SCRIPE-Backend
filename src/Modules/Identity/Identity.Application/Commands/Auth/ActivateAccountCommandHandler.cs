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
/// Activates an invited operator account by validating password policy, enforcing
/// failed-attempt throttling, atomically consuming the single-use setup token, updating profile
/// fields, recording password history, and publishing activation audit/email notifications.
/// </summary>
public sealed partial class ActivateAccountCommandHandler
    : IRequestHandler<ActivateAccountCommand, Result<ActivateAccountResult>>
{
    private readonly IUserRepository _userRepository;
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
        IUserRepository userRepository,
        IPasswordMutationService passwordMutationService,
        IIdentityUnitOfWork unitOfWork,
        ISetupAccountCustomFieldService? customFieldService = null,
        IImageService? imageService = null,
        IMediaFileRegistrar? mediaFileRegistrar = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _userRepository = userRepository;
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
        var user = await _userRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (
            user == null
            || user.IsDeleted
            || !user.IsActive
            || user.AccountSetupTokenFailedAttempts >= PasswordResetToken.MaxVerificationAttempts
        )
        {
            return Error.Validation(
                ErrorCodes.OtpInvalidOrExpired,
                "Invalid or expired setup link"
            );
        }

        if (
            (
                user.Tenant is not null
                && (!user.Tenant.IsActive || user.Tenant.IsDeleted || user.Tenant.IsSuspended)
            )
            || (
                user.TenantId.HasValue
                && _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(user.TenantId.Value, ct)
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Organization is inactive or suspended. Please contact support."
            );
        }

        if (user.IsAccountActivated)
        {
            return Error.Validation(ErrorCodes.OtpInvalidOrExpired, "Account already activated");
        }

        if (
            user.AccountSetupTokenExpiry.HasValue
            && user.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return Error.Validation(
                ErrorCodes.OtpInvalidOrExpired,
                "Setup link has expired. Please contact your operator to resend the invitation."
            );
        }

        var recipientEmail = user.Email;
        var displayName = !string.IsNullOrWhiteSpace(request.FirstName)
            ? request.FirstName.Trim()
            : (user.FirstName ?? user.Username);
        var username = user.Username;
        var tenantName = user.Tenant?.Name ?? "";
        var auditDetail = JsonSerializer.Serialize(
            new
            {
                UserId = user.Id,
                Username = username,
                Action = "AccountActivated",
            }
        );

        // Validate policy & history BEFORE saving custom fields/images or consuming setup token (HTTP 422 preserves token).
        var validationContext = new PasswordValidationContext(
            TenantId: user.TenantId,
            Email: user.Email,
            Username: user.Username,
            FirstName: request.FirstName ?? user.FirstName,
            LastName: request.LastName ?? user.LastName,
            TenantName: user.Tenant?.Name,
            TenantCode: user.Tenant?.Code
        );
        var validationResult = await _passwordMutationService.ValidatePasswordCandidateAsync(
            PasswordPrincipalType.User,
            user.Id,
            user.PasswordHash,
            request.Password,
            user.TenantId,
            validationContext,
            checkCurrentAndHistory: true,
            ct
        );
        if (validationResult.IsFailure)
        {
            await _userRepository.TryIncrementSetupTokenFailedAttemptsAsync(user.Id, 5, ct);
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
                    !await _userRepository.TryConsumeSetupTokenAsync(
                        user.Id,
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

                var mutationResult = await _passwordMutationService.MutateUserPasswordAsync(
                    user,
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
                        "identity.user",
                        user.Id,
                        user.TenantId,
                        request.CustomFieldValues,
                        txCt
                    );
                    if (!customFieldResult.IsSuccess)
                    {
                        incrementFailedAttemptsOnRollback = true;
                        return customFieldResult.Error;
                    }
                }

                await ApplyProfileImageAsync(user, request.ProfileImageUrl, txCt);

                user.IsAccountActivated = true;
                user.AccountSetupTokenHash = null;
                user.AccountSetupTokenExpiry = null;
                user.AccountSetupTokenFailedAttempts = 0;

                if (!string.IsNullOrWhiteSpace(request.FirstName))
                {
                    user.FirstName = request.FirstName.Trim();
                }

                if (request.LastName != null)
                {
                    user.LastName = request.LastName.Trim();
                }

                if (request.PhoneNumber != null)
                {
                    user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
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
                await _userRepository.TryIncrementSetupTokenFailedAttemptsAsync(
                    user.Id,
                    PasswordResetToken.MaxVerificationAttempts,
                    ct
                );
            }

            return txResult.Error;
        }

        await _passwordMutationService.PublishPasswordChangedSideEffectsAsync(
            PasswordPrincipalType.User,
            user.Id,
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
            OperationalUsername: username,
            TenantName: tenantName
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
