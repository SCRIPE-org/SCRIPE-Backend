namespace Integrations.Domain.Entities;

/// <summary>
/// Execution environment bound to an <see cref="ApiKey"/> at creation time.
/// Values are persisted as integers with <see cref="Production"/> as the default
/// for backward compatibility with existing credentials, and are immutable after issuance.
/// </summary>
public enum ApiKeyEnvironment
{
    /// <summary>Production host credentials (<c>sc_live_</c> wire prefix).</summary>
    Production = 0,

    /// <summary>Staging host credentials (<c>sc_stage_</c> wire prefix).</summary>
    Staging = 1,

    /// <summary>Development host credentials (<c>sc_dev_</c> wire prefix).</summary>
    Development = 2,
}

/// <summary>
/// Wire prefix and strict parsing helpers for <see cref="ApiKeyEnvironment"/>.
/// Prefixes are purely UX/secret-scanner hints — runtime enforcement always compares
/// the persisted <see cref="ApiKey.Environment"/> column against host configuration.
/// </summary>
public static class ApiKeyEnvironmentExtensions
{
    /// <summary>Returns the canonical wire secret prefix for <paramref name="environment"/>.</summary>
    public static string GetWirePrefix(this ApiKeyEnvironment environment) =>
        environment switch
        {
            ApiKeyEnvironment.Production => "sc_live_",
            ApiKeyEnvironment.Staging => "sc_stage_",
            ApiKeyEnvironment.Development => "sc_dev_",
            _ => throw new ArgumentOutOfRangeException(
                nameof(environment),
                environment,
                "Unsupported API key environment."
            ),
        };

    /// <summary>
    /// Parses a named environment value strictly, rejecting numeric strings (such as <c>"0"</c> or <c>"99"</c>)
    /// and undefined values so configuration and query filters always fail closed.
    /// </summary>
    public static bool TryParseStrict(string? raw, out ApiKeyEnvironment environment)
    {
        environment = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (trimmed.All(c => char.IsAsciiDigit(c) || c == '-' || c == '+'))
            return false;

        if (!Enum.TryParse<ApiKeyEnvironment>(trimmed, ignoreCase: true, out var parsed))
            return false;

        if (!Enum.IsDefined(parsed))
            return false;

        environment = parsed;
        return true;
    }
}
