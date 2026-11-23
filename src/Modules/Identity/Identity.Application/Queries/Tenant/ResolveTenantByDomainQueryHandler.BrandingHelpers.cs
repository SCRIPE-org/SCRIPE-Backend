using System.Text.Json;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Theme, branding, and custom domain fallback helpers for <see cref="ResolveTenantByDomainQueryHandler"/>.
/// </summary>
public sealed partial class ResolveTenantByDomainQueryHandler
{
    /// <summary>
    /// Returns system-level branding defaults when no tenant is resolved.
    /// Used on base domain / localhost where no tenant context exists.
    /// </summary>
    private async Task<Result<PublicTenantBrandingDto>> ReturnSystemDefaults(CancellationToken ct)
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(null, ct);

        return new PublicTenantBrandingDto(
            TenantId: null!,
            Name: sys?.DefaultCompanyName ?? "SCRIPE",
            CompanyName: sys?.DefaultCompanyName,
            LogoUrl: sys?.DefaultLogoUrl,
            FaviconUrl: sys?.DefaultFaviconUrl,
            PrimaryColor: sys?.DefaultPrimaryColor,
            SecondaryColor: sys?.DefaultSecondaryColor,
            LoginHeadline: sys?.DefaultLoginHeadline,
            LoginSubtitle: sys?.DefaultLoginSubtitle,
            IdentityProviderMode: "inherit",
            LoginBrandingJson: sys?.LoginBrandingJson,
            LoginTextOverridesJson: null,
            CustomFeaturesJson: null,
            SlotConfigJson: sys?.SlotConfigJson,
            DashboardThemeJson: sys?.DashboardThemeJson,
            AuthPagesBrandingJson: null,
            TermsOfServiceUrl: sys?.DefaultTermsOfServiceUrl,
            PrivacyPolicyUrl: sys?.DefaultPrivacyPolicyUrl,
            IsSafeMode: false,
            Status: null,
            StatusReason: null,
            PasswordPolicy: passwordPolicy
        );
    }

    /// <summary>
    /// Deep-merge page-specific overrides into the base login branding.
    /// Server-side resolution: login tokens + page overrides → merged branding for that page.
    /// </summary>
    private static string MergePageBranding(
        string loginBrandingJson,
        string authPagesJson,
        string page
    )
    {
        try
        {
            using var authPagesDoc = JsonDocument.Parse(authPagesJson);
            var root = authPagesDoc.RootElement;

            // Navigate to pages.{page}
            if (
                !root.TryGetProperty("pages", out var pagesEl)
                || !pagesEl.TryGetProperty(page, out var pageEl)
            )
                return loginBrandingJson;

            // If page inherits login, return login branding as-is
            if (pageEl.TryGetProperty("inherit", out var inheritEl) && inheritEl.GetBoolean())
            {
                // Even with inherit=true, merge any overrides if present
                if (
                    !pageEl.TryGetProperty("overrides", out var overridesEl)
                    || overridesEl.ValueKind == JsonValueKind.Null
                    || overridesEl.EnumerateObject().Count() == 0
                )
                    return loginBrandingJson;

                return DeepMerge(loginBrandingJson, overridesEl.GetRawText());
            }

            // inherit=false: use overrides as standalone if present, else return login
            if (
                pageEl.TryGetProperty("overrides", out var standaloneEl)
                && standaloneEl.ValueKind != JsonValueKind.Null
            )
            {
                return DeepMerge(loginBrandingJson, standaloneEl.GetRawText());
            }

            return loginBrandingJson;
        }
        catch
        {
            return loginBrandingJson;
        }
    }

    /// <summary>
    /// Merge source JSON properties over target JSON. Source keys override target.
    /// </summary>
    private static string DeepMerge(string targetJson, string sourceJson)
    {
        try
        {
            using var targetDoc = JsonDocument.Parse(targetJson);
            using var sourceDoc = JsonDocument.Parse(sourceJson);

            var merged = new Dictionary<string, JsonElement>();

            foreach (var prop in targetDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            foreach (var prop in sourceDoc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();

            return JsonSerializer.Serialize(merged);
        }
        catch
        {
            return targetJson;
        }
    }
}
