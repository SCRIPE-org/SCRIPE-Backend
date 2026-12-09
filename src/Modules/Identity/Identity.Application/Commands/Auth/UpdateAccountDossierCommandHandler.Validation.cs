using System.Net.Mail;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Identity verification and dossier projection helpers for <see cref="UpdateAccountDossierCommandHandler"/>.
/// </summary>
public sealed partial class UpdateAccountDossierCommandHandler
{
    private async Task<Error?> ValidateIdentityChangeAsync(
        Identity.Domain.Entities.Admin admin,
        UpdateAccountDossierCommand request,
        string? incomingEmail,
        string? incomingUsername,
        bool emailChanged,
        bool usernameChanged,
        CancellationToken ct
    )
    {
        if (_sudoService is null)
        {
            return Error.Forbidden(
                "Identity.SudoRequired",
                "Cryptographic Sudo elevation is required before changing primary email or username."
            );
        }

        var sudoOutcome = await _sudoService.ValidateCurrentSessionElevationAsync(
            admin.Id,
            explicitToken: null,
            ct
        );
        if (!sudoOutcome.IsValid)
        {
            return Error.Forbidden(
                sudoOutcome.FailureCode ?? "Identity.SudoRequired",
                sudoOutcome.FailureMessage
                    ?? "Cryptographic Sudo elevation is required before changing primary email or username."
            );
        }

        if (emailChanged)
        {
            if (
                incomingEmail!.Length > 200
                || !MailAddress.TryCreate(incomingEmail, out var parsed)
                || !string.Equals(parsed.Address, incomingEmail, StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Please enter a valid email address."
                );
            }

            var existingByEmail = await _adminRepository.GetByEmailAsync(
                incomingEmail,
                admin.TenantId,
                ct
            );
            if (
                existingByEmail is not null
                && existingByEmail.Id != admin.Id
                && existingByEmail.TenantId == admin.TenantId
            )
            {
                return Error.Conflict(
                    "Identity.EmailAlreadyExists",
                    "That email address is already registered to another administrator in this workspace."
                );
            }
        }

        if (usernameChanged)
        {
            if (incomingUsername!.Length > 100)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Username must not exceed 100 characters."
                );
            }

            var usernameExists = await _adminRepository.UsernameExistsAsync(
                incomingUsername,
                excludeId: admin.Id,
                ct
            );
            if (usernameExists)
            {
                return Error.Conflict(
                    "Identity.UsernameAlreadyExists",
                    "That username is already in use by another administrator."
                );
            }
        }

        if (_otpService is not null)
        {
            var otpCode = request.VerificationOtpCode?.Trim();
            if (string.IsNullOrWhiteSpace(otpCode))
            {
                return Error.Validation(
                    "Identity.VerificationOtpRequired",
                    "A verification code is required before changing your primary email or username."
                );
            }

            var verificationEmail = (emailChanged ? incomingEmail! : admin.Email)
                .Trim()
                .ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(verificationEmail))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "No email address is available to verify this identity change."
                );
            }

            var otpResult = await _otpService.VerifyOtpAsync(
                verificationEmail,
                otpCode,
                OtpPurpose.EmailVerification,
                ct
            );
            if (!otpResult.IsValid)
            {
                return Error.Validation(
                    "Identity.InvalidVerificationOtp",
                    otpResult.ErrorMessage ?? "Invalid or expired verification code."
                );
            }
        }

        return null;
    }

    private async Task DispatchIdentityChangeNotificationAsync(
        Identity.Domain.Entities.Admin admin,
        List<string> changes,
        CancellationToken ct
    )
    {
        try
        {
            await _notificationService!.SendAsync(
                "Verified Account Identifier Updated",
                $"Your primary account identifier was updated ({string.Join(", ", changes)}).",
                Core.Domain.Enums.NotificationType.Warning,
                Core.Domain.Enums.NotificationTarget.User,
                userId: admin.Id,
                tenantId: admin.TenantId,
                category: Core.Domain.Enums.NotificationCategory.Security,
                actionUrl: "/account/dossier",
                ct: ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(
                ex,
                "Post-commit dossier identity change notification failed for admin {AdminId}.",
                admin.Id
            );
        }
    }

    private async Task<Result<AccountDossierDto>> ResolveDossierAsync(
        Identity.Domain.Entities.Admin admin,
        CancellationToken ct
    )
    {
        if (_sender is not null)
        {
            var refreshed = await _sender.Send(new GetAccountDossierQuery(), ct);
            if (refreshed.IsSuccess)
                return refreshed;
        }

        return new AccountDossierDto(
            admin.Id.ToString(),
            admin.Username,
            admin.Email,
            admin.IsAccountActivated,
            admin.FirstName,
            admin.LastName,
            admin.PhoneNumber,
            admin.ProfileImageUrl,
            admin.StaffCode,
            admin.Bio,
            admin.ClubAffiliation,
            admin.ActiveBranchName,
            admin.IsAvailableForOperations,
            "UTC",
            admin.CreatedAt,
            admin.LastLoginAt,
            Array.Empty<AccountClubMembershipDto>(),
            Array.Empty<SetupCustomFieldDto>(),
            admin.RowVersion
        );
    }
}
