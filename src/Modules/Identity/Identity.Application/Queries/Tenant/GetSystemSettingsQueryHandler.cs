using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SYSTEM SETTINGS (GET / UPDATE) â€” platform defaults
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetSystemSettingsQueryHandler
    : IQueryHandler<GetSystemSettingsQuery, SystemSettingsResponse>
{
    private readonly ICustomizationRepository _customizationRepo;

    public GetSystemSettingsQueryHandler(ICustomizationRepository customizationRepo)
    {
        _customizationRepo = customizationRepo;
    }

    public async Task<Result<SystemSettingsResponse>> Handle(
        GetSystemSettingsQuery request, CancellationToken ct)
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
