using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Domain.RowLevelSecurity;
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
    private readonly IRlsElevationScope? _rlsElevation;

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
        IIdentityProviderRepository? identityProviderRepository = null,
        IRlsElevationScope? rlsElevation = null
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
        _rlsElevation = rlsElevation;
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

        // Validate Data Scope and authorization BEFORE checking payload or opening elevated read
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.update",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        if (TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(request))
        {
            return Error.Forbidden(
                "Identity.SecurityPolicyMutationForbidden",
                "Security policy settings cannot be modified through general tenant settings. Use the dedicated security policy endpoint (requires tenant_security_policy.update)."
            );
        }

        // Load tenant with settings under conditional cross-tenant elevation after authorization
        Identity.Domain.Entities.Tenant? tenant;
        var requiresCrossTenantReadElevation =
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId;
        using (
            var readScope = requiresCrossTenantReadElevation
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "UpdateTenantSettingsCommandHandler.LoadTenantSettings"
                )
                : null
        )
        {
            tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        }

        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var existingRowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;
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

        // Quota / audit controls are platform- or ancestor-owned: a tenant principal (home claim or
        // standing TenantMembership acting in the target tenant) may not raise quotas or weaken audit.
        var isSelfOrMembershipEdit =
            _currentUser.ClaimTenantId == tenantId
            || (_currentUser.IsMembershipContext && _currentUser.EffectiveTenantId == tenantId);
        if (
            isSelfOrMembershipEdit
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

        // Create or update settings
        var settings = tenant.Settings
            ?? new Identity.Domain.Entities.TenantSettings { TenantId = tenantId };

        // Apply quota, audit, and branding updates (security policies live under security-policy endpoints)
        if (request.MaxAdmins.HasValue)
            settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue)
            settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue)
            settings.MaxSubTenants = request.MaxSubTenants.Value;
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

        if (ApplyCustomizationSettings(request, settings) is { } customizationErr)
        {
            return customizationErr;
        }

        tenant.Settings = settings;
        settings.AdvanceRowVersion();
        var requiresCrossTenantElevation =
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId;
        try
        {
            using (
                var rlsScope = requiresCrossTenantElevation
                    ? _rlsElevation?.Begin(
                        RlsElevationReason.PlatformCrossTenant,
                        "UpdateTenantSettingsCommandHandler.PersistSettings"
                    )
                    : null
            )
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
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
