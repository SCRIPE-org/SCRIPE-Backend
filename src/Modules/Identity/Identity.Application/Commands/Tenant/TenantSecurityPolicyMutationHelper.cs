using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Shared security policy validation, mutation, concurrency check, and detection helpers
/// enforcing separation between branding/customization updates and tenant security policy updates.
/// </summary>
internal static class TenantSecurityPolicyMutationHelper
{
    internal sealed record SecurityPolicyPatch(
        int? PasswordMinLength,
        bool? PasswordRequireUppercase,
        bool? PasswordRequireNumber,
        bool? PasswordRequireSpecial,
        bool? PasswordRequireLowercase,
        int? PasswordHistoryCount,
        int? PasswordExpiryDays,
        bool? CheckBreachedPasswords,
        int? LoginLockoutThreshold,
        int? LoginLockoutMinutes,
        bool? Require2FA,
        string? IdentityProviderMode,
        TenantAuthenticationMode? AuthenticationMode,
        bool? AllowOwnerBreakGlassLocalLogin,
        VenueOperatorScopeMode? VenueOperatorScopeMode,
        byte[]? RowVersion
    );

    internal static bool HasSecurityPolicyMutation(UpdateCurrentTenantSettingsCommand request) =>
        request.PasswordMinLength.HasValue
        || request.PasswordRequireUppercase.HasValue
        || request.PasswordRequireNumber.HasValue
        || request.PasswordRequireSpecial.HasValue
        || request.PasswordRequireLowercase.HasValue
        || request.PasswordHistoryCount.HasValue
        || request.PasswordExpiryDays.HasValue
        || request.CheckBreachedPasswords.HasValue
        || request.LoginLockoutThreshold.HasValue
        || request.LoginLockoutMinutes.HasValue
        || request.Require2FA.HasValue
        || request.IdentityProviderMode != null
        || request.AuthenticationMode.HasValue
        || request.AllowOwnerBreakGlassLocalLogin.HasValue
        || request.VenueOperatorScopeMode.HasValue;

    internal static bool HasSecurityPolicyMutation(UpdateTenantSettingsCommand request) =>
        request.PasswordMinLength.HasValue
        || request.PasswordRequireUppercase.HasValue
        || request.PasswordRequireNumber.HasValue
        || request.PasswordRequireSpecial.HasValue
        || request.PasswordRequireLowercase.HasValue
        || request.PasswordHistoryCount.HasValue
        || request.PasswordExpiryDays.HasValue
        || request.CheckBreachedPasswords.HasValue
        || request.LoginLockoutThreshold.HasValue
        || request.LoginLockoutMinutes.HasValue
        || request.Require2FA.HasValue
        || request.IdentityProviderMode != null
        || request.AuthenticationMode.HasValue
        || request.AllowOwnerBreakGlassLocalLogin.HasValue
        || request.VenueOperatorScopeMode.HasValue;

    internal static async Task<Result> ApplyAndPersistAsync(
        Guid tenantId,
        Domain.Entities.Tenant tenant,
        SecurityPolicyPatch patch,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker,
        IIdentityProviderRepository? identityProviderRepository,
        IAuditService? auditService,
        CancellationToken ct
    )
    {
        var settings = tenant.Settings!;

        if (
            settings.RowVersion is { Length: > 0 }
            && (
                patch.RowVersion is null or { Length: 0 }
                || !AccountConcurrencyHelper.MatchesVersion(settings.RowVersion, patch.RowVersion)
            )
        )
        {
            var conflictMsg = localizer["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "Security policy settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (patch.Require2FA == true && featureChecker != null)
        {
            var twoFactorEnabled = await featureChecker.IsEnabledAsync(
                tenantId,
                "Identity.2FA.Enabled",
                ct
            );
            if (!twoFactorEnabled)
            {
                return Error.Validation(
                    ErrorCodes.FeatureDisabled,
                    localizer["tenant.require2FaFeatureDisabled"]
                        ?? "Two-factor authentication cannot be enforced while the Identity.2FA.Enabled feature is disabled."
                );
            }
        }

        if (patch.AuthenticationMode == TenantAuthenticationMode.SsoOnly)
        {
            if (identityProviderRepository == null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one active external SSO identity provider is required before switching AuthenticationMode to SsoOnly."
                );
            }

            var mode = patch.IdentityProviderMode ?? settings.IdentityProviderMode;
            var adminProviders = await identityProviderRepository.GetEnabledForAdminsAsync(
                tenantId,
                mode,
                ct
            );
            var userProviders = await identityProviderRepository.GetEnabledForUsersAsync(
                tenantId,
                mode,
                ct
            );

            if (adminProviders.Count == 0 && userProviders.Count == 0)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one active external SSO identity provider must be enabled before enforcing SsoOnly."
                );
            }
        }

        if (patch.PasswordMinLength.HasValue)
            settings.PasswordMinLength = patch.PasswordMinLength.Value;
        if (patch.PasswordRequireUppercase.HasValue)
            settings.PasswordRequireUppercase = patch.PasswordRequireUppercase.Value;
        if (patch.PasswordRequireNumber.HasValue)
            settings.PasswordRequireNumber = patch.PasswordRequireNumber.Value;
        if (patch.PasswordRequireSpecial.HasValue)
            settings.PasswordRequireSpecial = patch.PasswordRequireSpecial.Value;
        if (patch.PasswordRequireLowercase.HasValue)
            settings.PasswordRequireLowercase = patch.PasswordRequireLowercase.Value;
        if (patch.PasswordHistoryCount.HasValue)
            settings.PasswordHistoryCount = patch.PasswordHistoryCount.Value;
        if (patch.PasswordExpiryDays.HasValue)
            settings.PasswordExpiryDays = patch.PasswordExpiryDays.Value;
        if (patch.CheckBreachedPasswords.HasValue)
            settings.CheckBreachedPasswords = patch.CheckBreachedPasswords.Value;
        if (patch.LoginLockoutThreshold.HasValue)
            settings.LoginLockoutThreshold = patch.LoginLockoutThreshold.Value;
        if (patch.LoginLockoutMinutes.HasValue)
            settings.LoginLockoutMinutes = patch.LoginLockoutMinutes.Value;
        if (patch.Require2FA.HasValue)
            settings.Require2FA = patch.Require2FA.Value;
        if (patch.IdentityProviderMode != null)
            settings.IdentityProviderMode = patch.IdentityProviderMode;
        if (patch.AuthenticationMode.HasValue)
            settings.AuthenticationMode = patch.AuthenticationMode.Value;
        if (patch.AllowOwnerBreakGlassLocalLogin.HasValue)
            settings.AllowOwnerBreakGlassLocalLogin = patch.AllowOwnerBreakGlassLocalLogin.Value;
        if (patch.VenueOperatorScopeMode.HasValue)
            settings.VenueOperatorScopeMode = patch.VenueOperatorScopeMode.Value;

        settings.ModifiedAt = DateTime.UtcNow;
        settings.ModifiedBy = currentUser.Id;
        settings.AdvanceRowVersion();

        tenantRepository.Update(tenant);

        var conflictError = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            unitOfWork,
            "Security policy settings were modified by another operation. Please refresh and retry.",
            ct
        );
        if (conflictError != null)
        {
            return conflictError;
        }

        if (auditService != null)
        {
            await auditService.LogSecurityEventAsync(
                "Tenant.SecurityPolicyUpdated",
                JsonSerializer.Serialize(
                    new
                    {
                        TenantId = tenantId,
                        ActorId = currentUser.Id,
                        patch.Require2FA,
                        AuthenticationMode = patch.AuthenticationMode?.ToString(),
                    }
                ),
                ct
            );
        }

        return Result.Success();
    }
}
