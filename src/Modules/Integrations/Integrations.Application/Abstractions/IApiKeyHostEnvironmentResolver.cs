using Integrations.Domain.Entities;

namespace Integrations.Application.Abstractions;

/// <summary>
/// Configuration options controlling runtime <see cref="ApiKey.Environment"/> verification.
/// </summary>
public sealed class ApiKeyRuntimeOptions
{
    public const string SectionName = "ApiKeys";

    /// <summary>
    /// Optional explicit environment label (<c>Production</c>, <c>Staging</c>, or <c>Development</c>).
    /// Ignored when <c>IHostEnvironment.IsProduction()</c> is true (Production is non-overridable).
    /// </summary>
    public string? HostEnvironment { get; set; }

    /// <summary>
    /// When true (default), requests fail closed on environment mismatch or invalid host config.
    /// Production hosts always enforce strict matching regardless of this flag.
    /// </summary>
    public bool EnforceEnvironmentMatch { get; set; } = true;
}

/// <summary>
/// Outcome of resolving the current host's effective <see cref="ApiKeyEnvironment"/>.
/// </summary>
public readonly record struct ApiKeyHostEnvironmentResolution(
    bool IsValid,
    ApiKeyEnvironment Environment,
    string? ErrorCode = null,
    string? ErrorMessage = null
)
{
    /// <summary>Successful resolution.</summary>
    public static ApiKeyHostEnvironmentResolution Ok(ApiKeyEnvironment environment) =>
        new(true, environment);

    /// <summary>Fail-closed resolution error.</summary>
    public static ApiKeyHostEnvironmentResolution Invalid(string errorCode, string errorMessage) =>
        new(false, ApiKeyEnvironment.Production, errorCode, errorMessage);
}

/// <summary>
/// Resolves the active host's authoritative <see cref="ApiKeyEnvironment"/> for fail-closed
/// enforcement inside <c>ApiKeyUsageMiddleware</c>.
/// </summary>
public interface IApiKeyHostEnvironmentResolver
{
    /// <summary>Resolves the current host environment or returns a fail-closed error.</summary>
    ApiKeyHostEnvironmentResolution Resolve();
}
