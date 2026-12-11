using API.Security;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace API.Extensions;

/// <summary>
/// CORS configuration settings from appsettings.json
/// </summary>
public class CorsSettings
{
    public const string SectionName = "Cors";

    /// <summary>
    /// Allowed origins for Production policy.
    /// Must be configured for non-development environments.
    /// Example: ["https://myapp.com", "https://admin.myapp.com"]
    /// </summary>
    public string[]? AllowedOrigins { get; set; }

    /// <summary>
    /// Whether to allow credentials (cookies, authorization headers).
    /// Only works when AllowedOrigins is specified (not with AllowAll).
    /// </summary>
    public bool AllowCredentials { get; set; } = false;
}

/// <summary>
/// CORS configuration extension methods.
/// Separates CORS logic from Program.cs for cleaner architecture.
/// </summary>
public static class CorsConfiguration
{
    /// <summary>
    /// Add CORS policies to the service collection.
    /// Reads configuration from appsettings.json "Cors" section.
    /// </summary>
    public static IServiceCollection AddCorsConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var corsSettings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
            ?? new CorsSettings();

        services.AddCors(options =>
        {
            // Development policy: allow configured origins plus http(s)://localhost:3000 and http(s)://*.localhost:3000
            // for local multi-tenant subdomain routing.
            options.AddPolicy("Development", builder =>
                builder
                    .SetIsOriginAllowed(origin =>
                        API.Security.CorsOriginValidator.IsDevelopmentOriginAllowed(
                            origin,
                            corsSettings.AllowedOrigins
                        )
                    )
                    .AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials()
                    // P1.11: Expose X-CSRF-Token so cross-origin SPAs can read the signed CSRF token
                    // and Content-Disposition so authenticated downloads can read server filenames.
                    .WithExposedHeaders(
                        "X-SignalR-User-Agent",
                        "X-CSRF-Token",
                        "Deprecation",
                        "Content-Disposition"
                    )
                    // P1.10: Cache preflight for 1 hour — halves latency for cross-origin requests
                    .SetPreflightMaxAge(TimeSpan.FromHours(1))
            );

            // Production policy: Restricted origins from configuration with wildcard subdomain support
            options.AddPolicy("Production", builder =>
            {
                if (corsSettings.AllowedOrigins?.Length > 0)
                {
                    builder
                        // S0.14+: hardened, lookalike-safe matcher — https-only, label-boundary
                        // wildcard subdomains, no embedded credentials. Rejects e.g.
                        // https://admin.scripe.org.evil.com and https://evil-admin.scripe.org.
                        // See API.Security.CorsOriginValidator (unit-tested).
                        .SetIsOriginAllowed(origin =>
                            API.Security.CorsOriginValidator.IsAllowed(
                                origin,
                                corsSettings.AllowedOrigins
                            )
                        )
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        // P1.10: Cache preflight for 1 hour
                        .SetPreflightMaxAge(TimeSpan.FromHours(1));

                    if (corsSettings.AllowCredentials)
                    {
                        builder
                            .AllowCredentials()
                            // P1.11: Expose X-CSRF-Token so cross-origin SPAs can read the signed CSRF token
                            // and Content-Disposition so authenticated downloads can read server filenames.
                            .WithExposedHeaders(
                                "X-CSRF-Token",
                                "Deprecation",
                                "Content-Disposition"
                            );
                    }
                    else
                    {
                        builder.WithExposedHeaders("Deprecation", "Content-Disposition");
                    }
                }
                else
                {
                    // S0.14: Restrictive default — block all origins
                    // The actual fail-closed validation happens in UseCorsConfiguration
                    builder.SetIsOriginAllowed(_ => false).AllowAnyMethod().AllowAnyHeader();
                }
            });

            // S0.14: AllowAll policy REMOVED — was a security risk.
            // Use "Development" or "Production" policies instead.
        });

        // GAP-02: Dynamic verified custom-domain CORS policy provider resolves scoped
        // IVerifiedOriginEvaluator per request from HttpContext.RequestServices.
        services.Replace(
            ServiceDescriptor.Singleton<ICorsPolicyProvider, DynamicVerifiedCorsPolicyProvider>()
        );

        return services;
    }

    /// <summary>
    /// Use the appropriate CORS policy based on environment.
    /// Development uses "Development" policy, Production uses "Production" policy.
    /// S0.14: Fails closed — throws at startup if Production is selected without configured origins.
    /// </summary>
    public static IApplicationBuilder UseCorsConfiguration(
        this IApplicationBuilder app,
        IWebHostEnvironment environment
    )
    {
        if (!environment.IsDevelopment())
        {
            // S0.14: Fail closed — crash early if CORS origins not configured for production
            var config = app.ApplicationServices.GetRequiredService<IConfiguration>();
            var corsSettings = config.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
            if (corsSettings?.AllowedOrigins is null || corsSettings.AllowedOrigins.Length == 0)
            {
                throw new InvalidOperationException(
                    "CORS AllowedOrigins must be configured for non-development environments. "
                        + "Set \"Cors:AllowedOrigins\" in appsettings.json or appsettings.Production.json."
                );
            }
        }

        var policyName = environment.IsDevelopment() ? "Development" : "Production";
        return app.UseCors(policyName);
    }
}
