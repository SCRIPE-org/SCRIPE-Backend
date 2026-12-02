using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace Core.Infrastructure.Security;

/// <summary>
/// Resolves the shared HMAC secret for internal service-to-service calls and fails closed when it is
/// missing, still a publicly known development/placeholder constant, or stored in production settings
/// outside Development.
/// </summary>
public static class InternalApiKeyProvider
{
    /// <summary>Publicly known development-only key; never acceptable outside Development.</summary>
    public const string DevelopmentDefault = "SCRIPE_DEV_INTERNAL_KEY_not_for_production";

    /// <summary>Legacy development fallback key; never acceptable outside Development.</summary>
    public const string LegacyDevelopmentDefault =
        "SCRIPE_DEV_INTERNAL_KEY_change_me_in_every_deployed_environment";

    private const string PlaceholderPrefix = "change-this";
    private const string ReplaceWithPrefix = "REPLACE_WITH_";
    private const string DevKeyPrefix = "SCRIPE_DEV_INTERNAL_KEY";

    /// <summary>
    /// Determines whether <paramref name="key"/> matches a known development default or template
    /// placeholder value that must be rejected outside Development.
    /// </summary>
    /// <param name="key">Candidate internal API key string.</param>
    /// <returns><c>true</c> if the key is a known development or placeholder secret; otherwise, <c>false</c>.</returns>
    public static bool IsKnownDevelopmentOrPlaceholderKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var trimmed = key.Trim();
        return string.Equals(trimmed, DevelopmentDefault, StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, LegacyDevelopmentDefault, StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith(DevKeyPrefix, StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith(ReplaceWithPrefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether <c>Security:InternalApiKey</c> has a non-empty value directly inside
    /// <c>appsettings.Production.json</c>.
    /// </summary>
    /// <param name="configuration">Application configuration root to inspect.</param>
    /// <returns><c>true</c> if <c>appsettings.Production.json</c> specifies a non-empty internal key; otherwise, <c>false</c>.</returns>
    public static bool IsConfiguredInProductionAppSettings(IConfiguration configuration)
    {
        if (configuration is not IConfigurationRoot root)
            return false;

        foreach (var provider in root.Providers)
        {
            if (
                provider is not JsonConfigurationProvider json
                || !string.Equals(
                    Path.GetFileName(json.Source.Path),
                    "appsettings.Production.json",
                    StringComparison.OrdinalIgnoreCase
                )
                || !provider.TryGet(
                    InternalServiceOnlyFilter.InternalApiKeyConfigPath,
                    out var value
                )
                || string.IsNullOrWhiteSpace(value)
            )
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the configured internal API key. In Development a missing key falls back to
    /// <see cref="DevelopmentDefault"/>; in any other environment a missing, placeholder, known-dev,
    /// or <c>appsettings.Production.json</c>-resident key throws.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <returns>The shared secret to sign or verify internal requests with.</returns>
    /// <exception cref="InvalidOperationException">
    /// The key is unset, matches a known development/placeholder key, or is set in
    /// <c>appsettings.Production.json</c> outside Development.
    /// </exception>
    public static string Resolve(IConfiguration configuration)
    {
        var key = configuration[InternalServiceOnlyFilter.InternalApiKeyConfigPath];
        var isDevelopment = IsDevelopment();

        if (!isDevelopment && IsConfiguredInProductionAppSettings(configuration))
        {
            throw new InvalidOperationException(
                $"{InternalServiceOnlyFilter.InternalApiKeyConfigPath} is present in appsettings.Production.json. "
                    + "Move it to an external secret provider or environment variable and rotate it if it was shared."
            );
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            if (isDevelopment)
                return DevelopmentDefault;

            throw new InvalidOperationException(
                $"{InternalServiceOnlyFilter.InternalApiKeyConfigPath} is not configured. "
                    + "Set a unique secret for this environment (secrets manager / environment variable)."
            );
        }

        if (!isDevelopment && IsKnownDevelopmentOrPlaceholderKey(key))
        {
            throw new InvalidOperationException(
                $"{InternalServiceOnlyFilter.InternalApiKeyConfigPath} is set to a development or placeholder key. "
                    + "Configure a unique secret for this environment."
            );
        }

        return key;
    }

    private static bool IsDevelopment()
    {
        var env =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? "Production";
        return env.Equals("Development", StringComparison.OrdinalIgnoreCase);
    }
}
