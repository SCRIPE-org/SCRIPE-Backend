using API.Extensions;
using Core.Application.Abstractions;
using Identity.Application.Options;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Singleton <see cref="ICorsPolicyProvider"/> that delegates static allowlist evaluation to the
/// configured <c>Development</c>/<c>Production</c> CORS policy and dynamically authorizes active,
/// verified custom tenant domains per request via scoped <see cref="IVerifiedOriginEvaluator"/>
/// without capturing scoped services in a singleton (<c>GAP-02</c>).
/// </summary>
public sealed class DynamicVerifiedCorsPolicyProvider : ICorsPolicyProvider
{
    private readonly DefaultCorsPolicyProvider _fallbackProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="DynamicVerifiedCorsPolicyProvider"/>.
    /// </summary>
    /// <param name="corsOptions">Configured ASP.NET Core CORS options.</param>
    public DynamicVerifiedCorsPolicyProvider(IOptions<CorsOptions> corsOptions)
    {
        _fallbackProvider = new DefaultCorsPolicyProvider(corsOptions);
    }

    /// <inheritdoc />
    public async Task<CorsPolicy?> GetPolicyAsync(HttpContext context, string? policyName)
    {
        var basePolicy = await _fallbackProvider.GetPolicyAsync(context, policyName);
        if (basePolicy is null)
            return null;

        var originValues = context.Request.Headers.Origin;
        if (originValues.Count != 1)
            return basePolicy;

        var origin = originValues[0];
        if (string.IsNullOrWhiteSpace(origin))
            return basePolicy;

        if (basePolicy.IsOriginAllowed?.Invoke(origin) == true)
            return basePolicy;

        var services = context.RequestServices;
        var federation = services?.GetService<IOptions<CentralFederationOptions>>()?.Value;
        if (federation is not { Enabled: true, EnableDynamicVerifiedDomainCorsAndCsrf: true })
            return basePolicy;

        var evaluator = services?.GetService<IVerifiedOriginEvaluator>();
        if (evaluator is null)
            return basePolicy;

        var isVerified = await evaluator.IsVerifiedOriginAsync(origin, context.RequestAborted);
        if (!isVerified)
            return basePolicy;

        return ClonePolicyForVerifiedOrigin(basePolicy, origin);
    }

    private static CorsPolicy ClonePolicyForVerifiedOrigin(CorsPolicy basePolicy, string origin)
    {
        var builder = new CorsPolicyBuilder()
            .SetIsOriginAllowed(candidate =>
                string.Equals(candidate, origin, StringComparison.OrdinalIgnoreCase)
            )
            .SetPreflightMaxAge(basePolicy.PreflightMaxAge ?? TimeSpan.FromHours(1));

        if (basePolicy.SupportsCredentials)
            builder.AllowCredentials();

        if (basePolicy.AllowAnyHeader)
            builder.AllowAnyHeader();
        else if (basePolicy.Headers.Count > 0)
            builder.WithHeaders([.. basePolicy.Headers]);

        if (basePolicy.AllowAnyMethod)
            builder.AllowAnyMethod();
        else if (basePolicy.Methods.Count > 0)
            builder.WithMethods([.. basePolicy.Methods]);

        var exposedHeaders = basePolicy
            .ExposedHeaders.Where(h =>
                !h.StartsWith("X-Scripe-Relay-Refresh-", StringComparison.OrdinalIgnoreCase)
            )
            .ToArray();

        builder.WithExposedHeaders(
            exposedHeaders.Length > 0 ? exposedHeaders : ["X-CSRF-Token", "Deprecation"]
        );

        return builder.Build();
    }
}
