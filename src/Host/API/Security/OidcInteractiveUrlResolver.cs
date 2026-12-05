using Core.Application.Abstractions;
using Core.Application.Settings;
using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Resolves the canonical interactive OpenIddict login and consent UI base URL, honoring
/// <c>OpenIddict:FrontendBaseUrl</c> when <see cref="CentralFederationOptions.DecoupleIdpInteractiveFrontendUrl"/>
/// is enabled while falling back safely to <see cref="TenancySettings.GetEffectiveAuthBaseUrl"/> (<c>GAP-03</c>).
/// </summary>
internal static class OidcInteractiveUrlResolver
{
    internal static string ResolveInteractiveFrontendBaseUrl(
        IConfiguration configuration,
        ITenantUrlResolver? tenantUrlResolver,
        IOptions<CentralFederationOptions>? federationOptions,
        IOptions<TenancySettings>? tenancyOptions
    )
    {
        var decoupled =
            federationOptions?.Value is { Enabled: true, DecoupleIdpInteractiveFrontendUrl: true };

        if (decoupled)
        {
            var openIddictUi = NormalizeBaseUrl(configuration["OpenIddict:FrontendBaseUrl"]);
            if (!string.IsNullOrEmpty(openIddictUi))
                return openIddictUi;

            var effectiveAuthBase = NormalizeBaseUrl(
                tenancyOptions?.Value.GetEffectiveAuthBaseUrl()
            );
            if (!string.IsNullOrEmpty(effectiveAuthBase))
                return effectiveAuthBase;

            var configuredAuthBase = NormalizeBaseUrl(configuration["Tenancy:AuthBaseUrl"]);
            if (!string.IsNullOrEmpty(configuredAuthBase))
                return configuredAuthBase;
        }

        return (
            tenantUrlResolver?.GetPlatformUrl(string.Empty)
            ?? configuration["Tenancy:FrontendBaseUrl"]
            ?? configuration["OpenIddict:FrontendBaseUrl"]
            ?? "http://localhost:3000"
        ).TrimEnd('/');
    }

    private static string? NormalizeBaseUrl(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return null;

        var trimmed = candidate.Trim().TrimEnd('/');
        return
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && (
                string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            )
            ? trimmed
            : null;
    }
}
