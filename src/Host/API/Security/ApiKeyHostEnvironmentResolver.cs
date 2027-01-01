using Integrations.Application.Abstractions;
using Integrations.Domain.Entities;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Strict host environment resolver for API key runtime verification.
/// <list type="bullet">
/// <item><description><c>IHostEnvironment.IsProduction()</c> always resolves to <see cref="ApiKeyEnvironment.Production"/> and cannot be overridden by config.</description></item>
/// <item><description>When <c>ApiKeys:HostEnvironment</c> is supplied on non-production hosts, it is parsed strictly (rejecting numeric strings and undefined values).</description></item>
/// <item><description>Unrecognized <c>IHostEnvironment.EnvironmentName</c> without valid <c>ApiKeys:HostEnvironment</c> fails closed.</description></item>
/// <item><description>When <c>IHostEnvironment</c> is absent (isolated unit tests without a host), defaults to <see cref="ApiKeyEnvironment.Production"/> unless explicit config is invalid.</description></item>
/// </list>
/// </summary>
public sealed class ApiKeyHostEnvironmentResolver(
    IHostEnvironment? hostEnvironment = null,
    IOptions<ApiKeyRuntimeOptions>? options = null
) : IApiKeyHostEnvironmentResolver
{
    public const string InvalidConfigurationCode = "API_KEY_HOST_ENV_INVALID";

    /// <inheritdoc />
    public ApiKeyHostEnvironmentResolution Resolve()
    {
        var configured = options?.Value?.HostEnvironment;

        // Production host identity is non-overridable fail-closed.
        if (hostEnvironment?.IsProduction() == true)
            return ApiKeyHostEnvironmentResolution.Ok(ApiKeyEnvironment.Production);

        // Explicit configuration takes precedence on non-production hosts and parses strictly.
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return ApiKeyEnvironmentExtensions.TryParseStrict(configured, out var parsed)
                ? ApiKeyHostEnvironmentResolution.Ok(parsed)
                : ApiKeyHostEnvironmentResolution.Invalid(
                    InvalidConfigurationCode,
                    "API key host environment configuration is invalid."
                );
        }

        // Isolated unit-test containers without IHostEnvironment default to Production
        // so existing credential tests stay strict and compatible.
        if (hostEnvironment is null)
            return ApiKeyHostEnvironmentResolution.Ok(ApiKeyEnvironment.Production);

        if (hostEnvironment.IsStaging())
            return ApiKeyHostEnvironmentResolution.Ok(ApiKeyEnvironment.Staging);

        if (hostEnvironment.IsDevelopment())
            return ApiKeyHostEnvironmentResolution.Ok(ApiKeyEnvironment.Development);

        // Unknown environment name (e.g. "QA", "Custom", empty) fails closed.
        return ApiKeyHostEnvironmentResolution.Invalid(
            InvalidConfigurationCode,
            "API key host environment cannot be determined safely."
        );
    }
}
