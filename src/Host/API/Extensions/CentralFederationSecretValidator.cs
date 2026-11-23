using Microsoft.Extensions.Configuration;

namespace API.Extensions;

/// <summary>
/// Validates non-development SAML entity/callback authority and central federation
/// S2S session relay secrets so production hosts fail closed rather than falling back
/// to request Host headers or weak HMAC keys (<c>SEC-SAML-01</c>, <c>SEC-RELAY-01</c>).
/// </summary>
internal static class CentralFederationSecretValidator
{
    private const string PlaceholderPrefix = "change-this";
    private const string RelaySecretKey = "Authentication:CentralFederation:SessionRelayHmacSecret";
    private const string RelayFlagKey =
        "Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay";
    private const string SamlSpBaseUrlKey = "Saml:SpBaseUrl";
    private const string SamlIdpEntityIdKey = "Saml:IdpEntityId";

    /// <summary>
    /// Appends startup validation errors when running outside Development/Testing and required
    /// SAML authority settings or session relay HMAC keys are missing, weak, or hardcoded.
    /// </summary>
    internal static void Validate(
        IHostEnvironment environment,
        IConfiguration configuration,
        List<string> errors,
        Func<IConfiguration, string, bool> isConfiguredInProductionAppSettings
    )
    {
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
            return;

        ValidateSamlAuthority(configuration, errors);
        ValidateSessionRelaySecret(
            configuration,
            errors,
            isConfiguredInProductionAppSettings
        );
    }

    private static void ValidateSamlAuthority(IConfiguration configuration, List<string> errors)
    {
        var spBaseUrl = configuration[SamlSpBaseUrlKey]?.Trim();
        if (string.IsNullOrWhiteSpace(spBaseUrl))
        {
            errors.Add(
                "Saml:SpBaseUrl is missing outside Development/Testing. Set 'Saml__SpBaseUrl' (e.g. 'https://api.scripe.org') so SAML ACS/EntityId never fall back to request Host headers."
            );
        }
        else if (
            spBaseUrl.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(spBaseUrl, UriKind.Absolute, out var spUri)
            || (spUri.Scheme != Uri.UriSchemeHttps && spUri.Scheme != Uri.UriSchemeHttp)
        )
        {
            errors.Add(
                "Saml:SpBaseUrl must be a valid absolute http(s) URL outside Development/Testing."
            );
        }

        var idpEntityId = configuration[SamlIdpEntityIdKey]?.Trim();
        if (string.IsNullOrWhiteSpace(idpEntityId))
        {
            errors.Add(
                "Saml:IdpEntityId is missing outside Development/Testing. Set 'Saml__IdpEntityId' (e.g. 'https://api.scripe.org/api/v1/auth/saml/metadata') so SAML IdP metadata never falls back to request Host headers."
            );
        }
        else if (idpEntityId.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Saml:IdpEntityId contains a placeholder value.");
        }
    }

    private static void ValidateSessionRelaySecret(
        IConfiguration configuration,
        List<string> errors,
        Func<IConfiguration, string, bool> isConfiguredInProductionAppSettings
    )
    {
        if (isConfiguredInProductionAppSettings(configuration, RelaySecretKey))
        {
            errors.Add(
                $"{RelaySecretKey} is present in appsettings.Production.json. Move it to an external secret provider and rotate it if it was shared."
            );
        }

        if (!configuration.GetValue<bool>(RelayFlagKey))
            return;

        var relaySecret = configuration[RelaySecretKey];
        if (string.IsNullOrWhiteSpace(relaySecret))
        {
            errors.Add(
                "Authentication:CentralFederation:SessionRelayHmacSecret is missing while EnableCustomDomainFirstPartySessionRelay is true. Set 'Authentication__CentralFederation__SessionRelayHmacSecret' (min 32 chars)."
            );
        }
        else if (relaySecret.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Authentication:CentralFederation:SessionRelayHmacSecret contains a placeholder value. Set a strong secret (min 32 chars)."
            );
        }
        else if (relaySecret.Length < 32)
        {
            errors.Add(
                $"Authentication:CentralFederation:SessionRelayHmacSecret is too short ({relaySecret.Length} chars). Must be at least 32 characters for HMAC-SHA256."
            );
        }
    }
}
