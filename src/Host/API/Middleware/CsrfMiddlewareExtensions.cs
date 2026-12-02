using API.Extensions;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Extension methods for registering <see cref="CsrfMiddleware"/>.
/// </summary>
public static class CsrfMiddlewareExtensions
{
    /// <summary>
    /// S0.15: Registers enterprise-grade CSRF protection middleware.
    /// Implements OWASP Signed Double-Submit Cookie + Sec-Fetch-Metadata + Origin validation + __Host- prefix.
    ///
    /// Must be placed AFTER UseAuthentication and BEFORE UseAuthorization.
    /// Requires 'Csrf:Secret' configuration key (min 32 chars, cryptographically random).
    /// Reads 'Cors:AllowedOrigins' to build the trusted origins whitelist for Layer 1.
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(
        this IApplicationBuilder app,
        Action<CsrfOptions>? configure = null
    )
    {
        var config = app.ApplicationServices.GetRequiredService<IConfiguration>();

        var csrfConfig =
            config.GetSection(CsrfConfiguration.SectionName).Get<CsrfConfiguration>()
            ?? new CsrfConfiguration();

        var corsSettings = config.GetSection("Cors").Get<CorsSettings>();
        var trustedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (corsSettings?.AllowedOrigins?.Length > 0)
        {
            foreach (var origin in corsSettings.AllowedOrigins)
            {
                if (!string.IsNullOrWhiteSpace(origin))
                    trustedOrigins.Add(origin);
            }
        }

        var env = app.ApplicationServices.GetService<IWebHostEnvironment>();
        var options = new CsrfOptions
        {
            HmacSecret = csrfConfig.Secret,
            TrustedOrigins = trustedOrigins,
            AllowDevelopmentLocalhostOrigins =
                env is not null && (env.IsDevelopment() || env.IsEnvironment("Testing")),
        };

        configure?.Invoke(options);

        var logger = app
            .ApplicationServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("CsrfMiddleware");
        logger.LogInformation(
            "CSRF middleware initialized with {Count} trusted origins: {Origins}",
            trustedOrigins.Count,
            string.Join(", ", trustedOrigins)
        );

        return app.UseMiddleware<CsrfMiddleware>(options);
    }
}
