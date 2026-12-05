using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateTenantSettingsCommand - update settings for a specific tenant
/// Requires: tenants.update permission
/// </summary>
public sealed partial class UpdateTenantSettingsCommandHandler
    : IRequestHandler<UpdateTenantSettingsCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPublisher _publisher;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IIdentityProviderRepository? _identityProviderRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateTenantSettingsCommandHandler"/>.
    /// </summary>
    public UpdateTenantSettingsCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IPublisher publisher,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IIdentityProviderRepository? identityProviderRepository = null
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _unitOfWork = unitOfWork;
        _publisher = publisher;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
        _identityProviderRepository = identityProviderRepository;
    }

    /// <summary>
    /// Updates configuration policies and branding settings for a specified tenant.
    /// </summary>
    public async Task<Result> Handle(UpdateTenantSettingsCommand request, CancellationToken ct)
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var tenantId = tenantIdDecrypted.Value;

        if (
            !_currentUser.HasPermission("tenants.update") || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.update",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var existingRowVersion = tenant.Settings?.RowVersion ?? tenant.RowVersion;
        if (
            request.RowVersion is { Length: > 0 }
            && existingRowVersion is { Length: > 0 }
            && !existingRowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Quota / audit controls are platform- or ancestor-owned: a tenant principal editing its
        // OWN tenant may not change them (it would let a tenant raise its own quotas / hide audit).
        if (
            _currentUser.ClaimTenantId == tenantId
            && TenantSettingsSelfEditGuard.ChangesPlatformOwnedFields(
                tenant.Settings,
                request.MaxAdmins,
                request.MaxRoles,
                request.MaxSubTenants,
                request.AuditEnabled,
                request.AuditRetentionDays
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Quota and audit settings can only be changed by a platform administrator or a parent tenant."
            );
        }

        if (
            request.Require2FA == true
            && _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(tenantId, "Identity.2FA.Enabled", ct)
        )
        {
            return Error.Validation(
                ErrorCodes.FeatureDisabled,
                _l["tenant.require2FaFeatureDisabled"]
            );
        }

        // Create or update settings
        var settings = tenant.Settings
            ?? new Identity.Domain.Entities.TenantSettings { TenantId = tenantId };

        if (request.VenueOperatorScopeMode.HasValue)
            settings.VenueOperatorScopeMode = request.VenueOperatorScopeMode.Value;

        // Apply updates (only if value provided)
        if (request.MaxAdmins.HasValue)
            settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue)
            settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue)
            settings.MaxSubTenants = request.MaxSubTenants.Value;
        if (request.PasswordMinLength.HasValue)
            settings.PasswordMinLength = request.PasswordMinLength.Value;
        if (request.PasswordRequireUppercase.HasValue)
            settings.PasswordRequireUppercase = request.PasswordRequireUppercase.Value;
        if (request.PasswordRequireLowercase.HasValue)
            settings.PasswordRequireLowercase = request.PasswordRequireLowercase.Value;
        if (request.PasswordRequireNumber.HasValue)
            settings.PasswordRequireNumber = request.PasswordRequireNumber.Value;
        if (request.PasswordRequireSpecial.HasValue)
            settings.PasswordRequireSpecial = request.PasswordRequireSpecial.Value;
        if (request.PasswordHistoryCount.HasValue)
            settings.PasswordHistoryCount = request.PasswordHistoryCount.Value;
        if (request.CheckBreachedPasswords.HasValue)
            settings.CheckBreachedPasswords = request.CheckBreachedPasswords.Value;
        if (request.PasswordExpiryDays.HasValue)
            settings.PasswordExpiryDays = request.PasswordExpiryDays.Value;
        if (request.LoginLockoutThreshold.HasValue)
            settings.LoginLockoutThreshold = request.LoginLockoutThreshold.Value;
        if (request.LoginLockoutMinutes.HasValue)
            settings.LoginLockoutMinutes = request.LoginLockoutMinutes.Value;
        if (request.Require2FA.HasValue)
            settings.Require2FA = request.Require2FA.Value;
        if (request.AuditRetentionDays.HasValue)
            settings.AuditRetentionDays = request.AuditRetentionDays.Value;
        if (request.AuditEnabled.HasValue)
            settings.AuditEnabled = request.AuditEnabled.Value;
        if (request.LogoUrl != null)
            settings.LogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null)
            settings.PrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null)
            settings.CompanyName = request.CompanyName;
        if (request.SecondaryColor != null)
            settings.SecondaryColor = request.SecondaryColor;
        if (request.FaviconUrl != null)
            settings.FaviconUrl = request.FaviconUrl;
        if (request.LoginHeadline != null)
            settings.LoginHeadline = request.LoginHeadline;
        if (request.LoginSubtitle != null)
            settings.LoginSubtitle = request.LoginSubtitle;
        if (request.IdentityProviderMode != null)
            settings.IdentityProviderMode = request.IdentityProviderMode;

        if (request.AuthenticationMode == Identity.Domain.Enums.TenantAuthenticationMode.SsoOnly)
        {
            var effectiveIdpMode = request.IdentityProviderMode
                ?? settings.IdentityProviderMode
                ?? "inherit";
            var hasActiveAdminSso = false;
            var hasActiveUserSso = false;
            if (_identityProviderRepository is not null)
            {
                var adminProviders = await _identityProviderRepository.GetEnabledForAdminsAsync(
                    tenantId,
                    effectiveIdpMode,
                    ct
                );
                var userProviders = await _identityProviderRepository.GetEnabledForUsersAsync(
                    tenantId,
                    effectiveIdpMode,
                    ct
                );
                hasActiveAdminSso = adminProviders.Any(p => p.EnabledForAdmins && !p.IsDeleted);
                hasActiveUserSso = userProviders.Any(p => p.EnabledForUsers && !p.IsDeleted);
            }

            if (!hasActiveAdminSso && !hasActiveUserSso)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one active SSO identity provider must be configured and enabled before enforcing SsoOnly authentication."
                );
            }
        }

        if (request.AuthenticationMode.HasValue)
            settings.AuthenticationMode = request.AuthenticationMode.Value;
        if (request.AllowOwnerBreakGlassLocalLogin.HasValue)
            settings.AllowOwnerBreakGlassLocalLogin = request.AllowOwnerBreakGlassLocalLogin.Value;

        ApplyCustomizationSettings(request, settings);

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        settings.AdvanceRowVersion();
        tenant.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Publish domain event for Entitlements module to react to quota/policy changes
        await _publisher.Publish(
            new DomainEventNotification<TenantSettingsChangedEvent>(
                new TenantSettingsChangedEvent(
                    TenantId: tenantId,
                    ChangedByAdminId: _currentUser.Id ?? Guid.Empty
                )
            ),
            ct
        );

        return Result.Success();
    }
}
