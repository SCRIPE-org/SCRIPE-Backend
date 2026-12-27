using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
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
internal static partial class TenantSecurityPolicyMutationHelper
{
    internal sealed class SecurityPolicyPatch(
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
    )
    {
        public int? PasswordMinLength { get; } = PasswordMinLength;
        public bool? PasswordRequireUppercase { get; } = PasswordRequireUppercase;
        public bool? PasswordRequireNumber { get; } = PasswordRequireNumber;
        public bool? PasswordRequireSpecial { get; } = PasswordRequireSpecial;
        public bool? PasswordRequireLowercase { get; } = PasswordRequireLowercase;
        public int? PasswordHistoryCount { get; } = PasswordHistoryCount;
        public int? PasswordExpiryDays { get; } = PasswordExpiryDays;
        public bool? CheckBreachedPasswords { get; } = CheckBreachedPasswords;
        public int? LoginLockoutThreshold { get; } = LoginLockoutThreshold;
        public int? LoginLockoutMinutes { get; } = LoginLockoutMinutes;
        public bool? Require2FA { get; } = Require2FA;
        public string? IdentityProviderMode { get; } = IdentityProviderMode;
        public TenantAuthenticationMode? AuthenticationMode { get; } = AuthenticationMode;
        public bool? AllowOwnerBreakGlassLocalLogin { get; } = AllowOwnerBreakGlassLocalLogin;
        public VenueOperatorScopeMode? VenueOperatorScopeMode { get; } = VenueOperatorScopeMode;
        public byte[]? RowVersion { get; } = RowVersion;
    }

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
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker,
        IIdentityProviderRepository? identityProviderRepository,
        IAuditService? auditService,
        ICustomizationRepository? customizationRepository,
        IHttpContextInfo? httpContextInfo,
        IRlsElevationScope? rlsElevation,
        CancellationToken ct,
        ITenantRepository? tenantRepository = null
    )
    {
        var expectedRowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;
        if (
            expectedRowVersion is null or { Length: 0 }
            || patch.RowVersion is null or { Length: 0 }
            || !AccountConcurrencyHelper.MatchesVersion(expectedRowVersion, patch.RowVersion)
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

        var createdLocalSettings = tenant.Settings is null;
        var settings = tenant.Settings
            ?? await ResolveOrInitializeLocalSettingsAsync(
                tenantId,
                tenant,
                tenantRepository,
                rlsElevation,
                ct
            );
        tenant.Settings = settings;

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

        var resultingAuthMode = patch.AuthenticationMode ?? settings.AuthenticationMode;
        var resultingIdpMode = patch.IdentityProviderMode ?? settings.IdentityProviderMode;
        var checksSsoProviders =
            patch.AuthenticationMode == TenantAuthenticationMode.SsoOnly
            || (
                patch.IdentityProviderMode != null
                && resultingAuthMode == TenantAuthenticationMode.SsoOnly
            );
        if (checksSsoProviders)
        {
            if (identityProviderRepository == null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one active external SSO identity provider is required before switching AuthenticationMode to SsoOnly."
                );
            }

            var userProviders = await identityProviderRepository.GetEnabledForOperationalUsersAsync(
                tenantId,
                resultingIdpMode,
                ct
            );
            var customerAccountProviders = await identityProviderRepository.GetEnabledForCustomerAccountsAsync(
                tenantId,
                resultingIdpMode,
                ct
            );

            if (userProviders.Count == 0 && customerAccountProviders.Count == 0)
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

        var securityAuditLog = BuildSecurityPolicyAuditLog(
            tenantId,
            settings,
            patch,
            currentUser,
            httpContextInfo
        );
        if (customizationRepository != null)
        {
            await customizationRepository.StageAuditOutboxAsync(securityAuditLog, ct);
        }

        var requiresCrossTenantElevation =
            !currentUser.EffectiveTenantId.HasValue
            || currentUser.EffectiveTenantId.Value != tenantId;

        Error? conflictError;
        using (
            var rlsScope = requiresCrossTenantElevation
                ? rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "TenantSecurityPolicyMutationHelper.PersistPolicy"
                )
                : null
        )
        {
            conflictError = await SaveChangesOrUniqueConflictAsync(
                unitOfWork,
                createdLocalSettings,
                localizer,
                ct
            );
        }

        if (conflictError != null)
        {
            return conflictError;
        }

        var hasDurableOutbox = customizationRepository != null;
        if (
            !unitOfWork.HasActiveTransaction
            || (
                !unitOfWork.TryRegisterPostCommitAction(postCommitCt =>
                    TryDeliverImmediateSecurityAuditAsync(
                        auditService,
                        securityAuditLog,
                        hasDurableOutbox,
                        postCommitCt
                    )
                ) && !hasDurableOutbox
            )
        )
        {
            await TryDeliverImmediateSecurityAuditAsync(
                auditService,
                securityAuditLog,
                hasDurableOutbox,
                ct
            );
        }

        return Result.Success();
    }
}
