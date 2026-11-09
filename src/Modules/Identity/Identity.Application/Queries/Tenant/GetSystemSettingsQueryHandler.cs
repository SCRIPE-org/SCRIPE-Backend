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
/// Executes read operations to resolve the <see cref="GetSystemSettings"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSystemSettingsQueryHandler
    : IRequestHandler<GetSystemSettingsQuery, Result<SystemSettingsResponse>>
{
    private readonly ICustomizationRepository _customizationRepo;

    public GetSystemSettingsQueryHandler(ICustomizationRepository customizationRepo)
    {
        _customizationRepo = customizationRepo;
    }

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
