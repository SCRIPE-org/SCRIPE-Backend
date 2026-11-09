namespace Core.Infrastructure.Security;

using Microsoft.Extensions.Configuration;

/// <summary>
/// Resolves the shared HMAC secret for internal service-to-service calls and fails closed when it is
/// missing or still the publicly known development constant outside Development.
/// </summary>
public static class InternalApiKeyProvider
{
    /// <summary>Publicly known development-only key; never acceptable outside Development.</summary>
    public const string DevelopmentDefault = "SCRIPE_DEV_INTERNAL_KEY_not_for_production";

    /// <summary>
    /// Returns the configured internal API key. In Development a missing key falls back to
    /// <see cref="DevelopmentDefault"/>; in any other environment a missing or default key throws.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <returns>The shared secret to sign or verify internal requests with.</returns>
    /// <exception cref="InvalidOperationException">The key is unset or default outside Development.</exception>
    public static string Resolve(IConfiguration configuration)
    {
        var key = configuration[InternalServiceOnlyFilter.InternalApiKeyConfigPath];
        var isDevelopment = IsDevelopment();

        if (string.IsNullOrWhiteSpace(key))
        {
            if (isDevelopment)
                return DevelopmentDefault;

            throw new InvalidOperationException(
                $"{InternalServiceOnlyFilter.InternalApiKeyConfigPath} is not configured. "
                    + "Set a unique secret for this environment (secrets manager / environment variable)."
            );
        }

        if (!isDevelopment && string.Equals(key, DevelopmentDefault, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{InternalServiceOnlyFilter.InternalApiKeyConfigPath} is set to the development default. "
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
