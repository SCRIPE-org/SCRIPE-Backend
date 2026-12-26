using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantSettingsQuery - get settings for a specific tenant
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantSettingsQueryHandler
    : IRequestHandler<GetTenantSettingsQuery, Result<TenantSettingsResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="securityPolicyService">Service for resolving inherited tenant settings and effective policies.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles <see cref="GetTenantSettingsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<TenantSettingsResponse>> Handle(
        GetTenantSettingsQuery request,
        CancellationToken ct
    )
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

        if (!_currentUser.HasPermission("tenants.view"))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope and delegated/tenant admission BEFORE opening any elevated cross-tenant read
        if (
            !await TenantSettingsDelegatedAccessGuard.CanAccessTargetTenantAsync(
                _currentUser,
                _dataScopeService,
                "tenants.view",
                tenantId,
                ct
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists and load target settings under scoped cross-tenant RLS elevation
        Identity.Domain.Entities.Tenant? tenant;
        var requiresCrossTenantReadElevation =
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId;
        using (
            var readScope = requiresCrossTenantReadElevation
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "GetTenantSettingsQueryHandler.LoadTenantSettings"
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

        // Return inherited settings + reconciled policy (or defaults if none exist)
        var settings = tenant.Settings
            ?? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId, ct);
        var effectivePolicy = await _securityPolicyService.GetEffectivePolicyAsync(tenantId, ct);
        return new TenantSettingsResponse
        {
            VenueOperatorScopeMode = settings?.VenueOperatorScopeMode
                ?? Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = effectivePolicy.Password.MinLength,
            PasswordRequireUppercase = effectivePolicy.Password.RequireUppercase,
            PasswordRequireLowercase = effectivePolicy.Password.RequireLowercase,
            PasswordRequireNumber = effectivePolicy.Password.RequireDigit,
            PasswordRequireSpecial = effectivePolicy.Password.RequireSpecial,
            PasswordHistoryCount = effectivePolicy.Password.HistoryCount,
            CheckBreachedPasswords = effectivePolicy.Password.CheckBreachedPasswords,
            PasswordExpiryDays = effectivePolicy.Password.ExpiryDays,
            LoginLockoutThreshold = effectivePolicy.Lockout.MaxAttempts,
            LoginLockoutMinutes = effectivePolicy.Lockout.LockoutMinutes,
            Require2FA = effectivePolicy.Mfa.Require2FA,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = TenantSettingsColorRules.NormalizeReadableHexColor(
                settings?.PrimaryColor
            ),
            CompanyName = settings?.CompanyName,
            SecondaryColor = TenantSettingsColorRules.NormalizeReadableHexColor(
                settings?.SecondaryColor
            ),
            FaviconUrl = settings?.FaviconUrl,
            LoginHeadline = settings?.LoginHeadline,
            LoginSubtitle = settings?.LoginSubtitle,
            IdentityProviderMode = settings?.IdentityProviderMode ?? "inherit",
            // Customization system
            LoginBrandingJson = settings?.LoginBrandingJson,
            DashboardThemeJson = settings?.DashboardThemeJson,
            DefaultThemeMode = TenantDisplayDefaultsHelper.ResolveThemeMode(
                settings?.DefaultThemeMode,
                settings?.DashboardThemeJson
            ),
            DefaultLanguage = TenantDisplayDefaultsHelper.ResolveLanguage(
                settings?.DefaultLanguage,
                settings?.DashboardThemeJson
            ),
            DefaultSidebarCollapsed = TenantDisplayDefaultsHelper.ResolveSidebarCollapsed(
                settings?.DefaultSidebarCollapsed,
                settings?.DashboardThemeJson
            ),
            AllowedLayoutsJson = settings?.AllowedLayoutsJson,
            AllowAdminThemeOverride = settings?.AllowUserPreferenceOverride
                ?? settings?.AllowAdminThemeOverride
                ?? false,
            AllowUserPreferenceOverride = settings?.AllowUserPreferenceOverride
                ?? settings?.AllowAdminThemeOverride
                ?? false,
            AllowedAdminSettingsJson =
                TenantDisplayDefaultsHelper.ResolveAllowedUserPreferencePathsJson(
                    settings?.AllowedUserPreferencePathsJson,
                    settings?.AllowedAdminSettingsJson
                ),
            AllowedUserPreferencePathsJson =
                TenantDisplayDefaultsHelper.ResolveAllowedUserPreferencePathsJson(
                    settings?.AllowedUserPreferencePathsJson,
                    settings?.AllowedAdminSettingsJson
                ),
            DraftBrandingJson = settings?.DraftBrandingJson,
            LoginTextOverridesJson = settings?.LoginTextOverridesJson,
            CustomFeaturesJson = settings?.CustomFeaturesJson,
            SlotConfigJson = settings?.SlotConfigJson,
            TermsOfServiceUrl = settings?.TermsOfServiceUrl,
            PrivacyPolicyUrl = settings?.PrivacyPolicyUrl,
            SettingsVersion = settings?.SettingsVersion ?? 0,
            IsSafeMode = settings?.IsSafeMode ?? false,
            AuthenticationMode = settings?.AuthenticationMode
                ?? Identity.Domain.Enums.TenantAuthenticationMode.Hybrid,
            AllowOwnerBreakGlassLocalLogin = settings?.AllowOwnerBreakGlassLocalLogin ?? true,
            RowVersion = tenant.Settings is not null
                ? tenant.Settings.RowVersion
                : tenant.RowVersion,
        };
    }
}
