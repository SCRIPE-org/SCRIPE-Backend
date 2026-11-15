using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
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

        if (!_currentUser.HasPermission("tenants.view") || !_currentUser.CanAccessTenant(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Return settings (or defaults if none exist)
        var settings = tenant.Settings;
        return new TenantSettingsResponse
        {
            VenueOperatorScopeMode =
                settings?.VenueOperatorScopeMode
                ?? Identity.Domain.Enums.VenueOperatorScopeMode.TenantWide,
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = settings?.PasswordMinLength ?? 8,
            PasswordRequireUppercase = settings?.PasswordRequireUppercase ?? true,
            PasswordRequireNumber = settings?.PasswordRequireNumber ?? true,
            PasswordRequireSpecial = settings?.PasswordRequireSpecial ?? false,
            PasswordExpiryDays = settings?.PasswordExpiryDays,
            LoginLockoutThreshold = settings?.LoginLockoutThreshold ?? 5,
            LoginLockoutMinutes = settings?.LoginLockoutMinutes ?? 15,
            Require2FA = settings?.Require2FA ?? false,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = settings?.PrimaryColor,
            CompanyName = settings?.CompanyName,
            SecondaryColor = settings?.SecondaryColor,
            FaviconUrl = settings?.FaviconUrl,
            LoginHeadline = settings?.LoginHeadline,
            LoginSubtitle = settings?.LoginSubtitle,
            IdentityProviderMode = settings?.IdentityProviderMode ?? "inherit",
            // Customization system
            LoginBrandingJson = settings?.LoginBrandingJson,
            DashboardThemeJson = settings?.DashboardThemeJson,
            AllowedLayoutsJson = settings?.AllowedLayoutsJson,
            AllowAdminThemeOverride = settings?.AllowAdminThemeOverride ?? false,
            AllowedAdminSettingsJson = settings?.AllowedAdminSettingsJson,
            DraftBrandingJson = settings?.DraftBrandingJson,
            LoginTextOverridesJson = settings?.LoginTextOverridesJson,
            CustomFeaturesJson = settings?.CustomFeaturesJson,
            SlotConfigJson = settings?.SlotConfigJson,
            TermsOfServiceUrl = settings?.TermsOfServiceUrl,
            PrivacyPolicyUrl = settings?.PrivacyPolicyUrl,
            SettingsVersion = settings?.SettingsVersion ?? 0,
            IsSafeMode = settings?.IsSafeMode ?? false,
        };
    }
}
