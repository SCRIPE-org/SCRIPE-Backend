using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

// ═══════════════════════════════════════════════════════════
// SYSTEM SETTINGS (GET / UPDATE) — platform defaults
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetSystemSettingsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSystemSettingsQueryHandler
    : IRequestHandler<GetSystemSettingsQuery, Result<SystemSettingsResponse>>
{
    private readonly ICustomizationRepository _customizationRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSystemSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="customizationRepo">Repository for querying tenant and system customization settings.</param>
    public GetSystemSettingsQueryHandler(ICustomizationRepository customizationRepo)
    {
        _customizationRepo = customizationRepo;
    }

    /// <summary>
    /// Handles <see cref="GetSystemSettingsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<SystemSettingsResponse>> Handle(
        GetSystemSettingsQuery request,
        CancellationToken ct
    )
    {
        var settings = await _customizationRepo.GetSystemSettingsAsync(ct);
        return new SystemSettingsResponse
        {
            DefaultThemeJson = settings?.DefaultThemeJson,
            LayoutCatalogJson = settings?.LayoutCatalogJson,
            SlotRegistryJson = settings?.SlotRegistryJson,
            // Login branding defaults
            LoginBrandingJson = settings?.LoginBrandingJson,
            SlotConfigJson = settings?.SlotConfigJson,
            DraftBrandingJson = settings?.DraftBrandingJson,
            DefaultCompanyName = settings?.DefaultCompanyName,
            DefaultLogoUrl = settings?.DefaultLogoUrl,
            DefaultFaviconUrl = settings?.DefaultFaviconUrl,
            DefaultLoginHeadline = settings?.DefaultLoginHeadline,
            DefaultLoginSubtitle = settings?.DefaultLoginSubtitle,
            DefaultPrimaryColor = settings?.DefaultPrimaryColor,
            DefaultSecondaryColor = settings?.DefaultSecondaryColor,
            DefaultTermsOfServiceUrl = settings?.DefaultTermsOfServiceUrl,
            DefaultPrivacyPolicyUrl = settings?.DefaultPrivacyPolicyUrl,
            DashboardThemeJson = settings?.DashboardThemeJson,
            SettingsVersion = settings?.SettingsVersion ?? 0,
        };
    }
}
