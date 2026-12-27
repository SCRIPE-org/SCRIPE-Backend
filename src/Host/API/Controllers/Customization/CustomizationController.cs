using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using global::Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Customization endpoints for tenant branding, settings, themes, dashboard presets, and system-level defaults.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/customization")]
[BelongsToModule("Customization")]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed partial class CustomizationController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILogger<CustomizationController> _logger;

    private static readonly TimeSpan BrandingSessionExpiration = TimeSpan.FromHours(24);

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizationController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="idEncryption">The identifier encryption service.</param>
    /// <param name="downloadService">The file download session service.</param>
    /// <param name="logger">The controller logger instance.</param>
    public CustomizationController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILogger<CustomizationController> logger
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _logger = logger;
    }

    // ═══════════════════════════════════════════════════════════════
    //  PRE-AUTH DOMAIN RESOLUTION (Anonymous)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Resolves a tenant by domain or code for public pre-authentication branding.
    /// </summary>
    /// <param name="domain">Optional tenant domain host name.</param>
    /// <param name="code">Optional tenant code fallback.</param>
    /// <param name="page">Optional target auth page identifier.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The public tenant branding with session-resolved asset URLs.</returns>
    [HttpGet("resolve")]
    [AllowAnonymous]
    [EnableRateLimiting("public-discovery")]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveTenantByDomain(
        [FromQuery] string? domain = null,
        [FromQuery] string? code = null,
        [FromQuery] string? page = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(domain) && string.IsNullOrWhiteSpace(code))
        {
            return this.BadRequestError("Either 'domain' or 'code' query parameter is required");
        }

        var query = new ResolveTenantByDomainQuery(domain, code, page);
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var branding = await ResolveDownloadableBrandingAsync(result.Value, ct);
        return Ok(branding);
    }

    /// <summary>
    /// The caller here has no Authorization header by definition (this action is
    /// [AllowAnonymous], reached by a pre-login visitor) so a raw LogoUrl/FaviconUrl
    /// path would 404 against /api/files/* (JWT-gated) and against
    /// DownloadsController.CreateSession (requires [Authorize] + medias.view).
    /// Delegates to <see cref="DownloadSessionUrlResolver"/> (shared with the
    /// SSO provider-icon path in GetEnabledIdentityProvidersQueryHandler) to mint a
    /// download session for each branding image server-side and hand back the
    /// session URL — this endpoint is trusted to expose exactly these
    /// already-public-by-design assets (they render on the same unauthenticated
    /// login page today as raw &lt;img&gt; src values). It does not widen who can
    /// mint a session for an arbitrary path: CreateSession's own auth requirement is
    /// untouched, and the resolver goes straight to IDownloadService (the same
    /// internal service CreateSession/CreateDownloadSessionCommand delegate to)
    /// rather than through the command pipeline, because AstraFlow's
    /// FeatureCheckBehavior rejects any IRequireFeature command from a tenant-less
    /// caller — which every anonymous pre-login visitor is by definition — before
    /// it would ever reach CreateDownloadSessionCommand's handler.
    /// </summary>
    private async Task<PublicTenantBrandingDto> ResolveDownloadableBrandingAsync(
        PublicTenantBrandingDto branding,
        CancellationToken ct
    )
    {
        var logoUrl = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            _downloadService,
            branding.LogoUrl,
            BrandingSessionExpiration,
            _logger,
            ct
        );
        var darkLogoUrl = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            _downloadService,
            branding.DarkLogoUrl,
            BrandingSessionExpiration,
            _logger,
            ct
        );
        var faviconUrl = await DownloadSessionUrlResolver.ToSessionUrlAsync(
            _downloadService,
            branding.FaviconUrl,
            BrandingSessionExpiration,
            _logger,
            ct
        );

        if (
            logoUrl == branding.LogoUrl
            && darkLogoUrl == branding.DarkLogoUrl
            && faviconUrl == branding.FaviconUrl
        )
        {
            return branding;
        }

        return branding with
        {
            LogoUrl = logoUrl,
            DarkLogoUrl = darkLogoUrl,
            FaviconUrl = faviconUrl,
        };
    }

    // ═══════════════════════════════════════════════════════════════
    //  TENANT BRANDING (Post-Login)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets branding settings for the current authenticated user's tenant (or system defaults).
    /// </summary>
    /// <returns>The tenant branding configuration, or no content when unavailable.</returns>
    [HttpGet("branding")]
    [ProducesResponseType(typeof(PublicTenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantBranding()
    {
        var result = await _mediator.Send(new GetCurrentTenantBrandingQuery());
        return result.IsSuccess ? Ok(result.Value) : NoContent();
    }

    // ═══════════════════════════════════════════════════════════════
    //  TENANT SETTINGS (Self-Service)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Gets settings for the current user's tenant.
    /// </summary>
    /// <returns>The tenant customization and security settings.</returns>
    [HttpGet("settings")]
    [PermissionRequired("tenant_settings.view")]
    [ProducesResponseType(typeof(TenantSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentTenantSettings()
    {
        var query = new GetCurrentTenantSettingsQuery();
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates branding and customization settings for the current user's tenant.
    /// Rejects security-policy, authentication/IdP, operational-scope, quota, and audit fields
    /// (SCRIPE-825 / VETO-825-01): use <c>PUT /api/v1/tenant-settings/security-policy</c>
    /// (<c>tenant_security_policy.update</c>) for security policy mutations.
    /// </summary>
    /// <param name="request">The tenant branding settings update payload.</param>
    /// <returns>No content when branding settings are updated; 403 if restricted fields are supplied.</returns>
    [HttpPut("settings")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCurrentTenantSettings(
        [FromBody] UpdateTenantSettingsRequest request
    )
    {
        if (HasRestrictedNonBrandingField(request))
        {
            return this.ErrorResult(
                Error.Forbidden(
                    "Identity.SecurityPolicyMutationForbidden",
                    "Security policy, authentication, operational-scope, quota, and audit settings cannot be modified through branding/customization settings. Use the dedicated security policy or tenant management endpoints."
                )
            );
        }

        var command = new UpdateCurrentTenantSettingsCommand(
            LogoUrl: request.LogoUrl,
            PrimaryColor: request.PrimaryColor,
            CompanyName: request.CompanyName,
            SecondaryColor: request.SecondaryColor,
            FaviconUrl: request.FaviconUrl,
            LoginHeadline: request.LoginHeadline,
            LoginSubtitle: request.LoginSubtitle,
            // Customization system (retired Studio JSON fields AllowedLayoutsJson, SlotConfigJson,
            // and DraftDashboardThemeJson are intentionally dropped as null no-ops so existing
            // columns stay intact without accepting new writes; DashboardThemeJson stays live
            // while CustomizationService.saveTenantDisplayPrefs persists display prefs).
            LoginBrandingJson: request.LoginBrandingJson,
            DashboardThemeJson: request.DashboardThemeJson,
            AllowedLayoutsJson: null,
            AllowUserThemeOverride: request.AllowUserThemeOverride,
            AllowedUserSettingsJson: request.AllowedUserSettingsJson,
            DraftBrandingJson: request.DraftBrandingJson,
            LoginTextOverridesJson: request.LoginTextOverridesJson,
            CustomFeaturesJson: request.CustomFeaturesJson,
            SlotConfigJson: null,
            AuthPagesBrandingJson: request.AuthPagesBrandingJson,
            DraftAuthPagesBrandingJson: request.DraftAuthPagesBrandingJson,
            TermsOfServiceUrl: request.TermsOfServiceUrl,
            PrivacyPolicyUrl: request.PrivacyPolicyUrl,
            DraftDashboardThemeJson: null,
            DefaultThemeMode: request.DefaultThemeMode,
            DefaultLanguage: request.DefaultLanguage,
            DefaultSidebarCollapsed: request.DefaultSidebarCollapsed,
            AllowUserPreferenceOverride: request.AllowUserPreferenceOverride,
            AllowedUserPreferencePathsJson: request.AllowedUserPreferencePathsJson
        )
        {
            RowVersion = request.RowVersion,
            StepUpToken = request.StepUpToken,
        };

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private static bool HasRestrictedNonBrandingField(UpdateTenantSettingsRequest request) =>
        request.MaxUsers.HasValue
        || request.MaxRoles.HasValue
        || request.MaxSubTenants.HasValue
        || request.PasswordMinLength.HasValue
        || request.PasswordRequireUppercase.HasValue
        || request.PasswordRequireLowercase.HasValue
        || request.PasswordRequireNumber.HasValue
        || request.PasswordRequireSpecial.HasValue
        || request.PasswordHistoryCount.HasValue
        || request.CheckBreachedPasswords.HasValue
        || request.PasswordExpiryDays.HasValue
        || request.LoginLockoutThreshold.HasValue
        || request.LoginLockoutMinutes.HasValue
        || request.Require2FA.HasValue
        || request.AuditRetentionDays.HasValue
        || request.AuditEnabled.HasValue
        || request.IdentityProviderMode != null
        || request.AuthenticationMode.HasValue
        || request.AllowOwnerBreakGlassLocalLogin.HasValue
        || request.VenueOperatorScopeMode.HasValue
        || request.OperationalScopeMode.HasValue;
}
