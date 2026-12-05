using System.Text.RegularExpressions;

namespace API.Extensions;

/// <summary>
/// Security settings from appsettings.json
/// </summary>
public class SecuritySettings
{
    public const string SectionName = "Security";

    /// <summary>
    /// Enable HSTS (HTTP Strict Transport Security).
    /// Only enable in production with a valid SSL certificate.
    /// </summary>
    public bool EnableHsts { get; set; } = false;

    /// <summary>
    /// Enable security response headers (X-Frame-Options, X-Content-Type-Options, etc.)
    /// </summary>
    public bool EnableSecurityHeaders { get; set; } = true;
}

/// <summary>
/// Security configuration extension methods.
/// Adds security headers and HSTS based on configuration.
/// </summary>
public static partial class SecurityConfiguration
{
    private const string DefaultPermissionsPolicy =
        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";

    [GeneratedRegex(
        @"^/api/v\d+(?:\.\d+)?/auth/saml/sso/?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex SamlSsoPathRegex();

    /// <summary>
    /// Configures HSTS options (365-day max-age with subdomains) for non-development hosts.
    /// </summary>
    public static IServiceCollection AddSecurityConfiguration(this IServiceCollection services)
    {
        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
            options.Preload = false;
        });

        return services;
    }

    /// <summary>
    /// Add security middleware to the application pipeline.
    /// Should be called early in the pipeline.
    /// </summary>
    public static IApplicationBuilder UseSecurityConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings = configuration
            .GetSection(SecuritySettings.SectionName)
            .Get<SecuritySettings>()
            ?? new SecuritySettings();

        // HSTS: Enforce HTTPS
        // S0.17: Force HSTS in non-development — defense in depth.
        // Even if EnableHsts is false in config, production MUST have HSTS.
        var environment = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>();
        if (settings.EnableHsts || !environment.IsDevelopment())
        {
            app.UseHsts();
        }

        // Security Headers Middleware
        if (settings.EnableSecurityHeaders)
        {
            app.Use(
                async (context, next) =>
                {
                    var config = context.RequestServices.GetRequiredService<IConfiguration>();
                    var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>()
                        ?? [];

                    ApplyDefaultSecurityHeaders(context.Response.Headers, corsOrigins);

                    context.Response.OnStarting(() =>
                    {
                        if (IsSamlPostBindingHtmlResponse(context))
                        {
                            context.Response.Headers["Content-Security-Policy"] =
                                BuildSamlPostBindingCsp(environment.IsDevelopment());
                        }

                        return Task.CompletedTask;
                    });

                    await next();
                }
            );
        }

        return app;
    }

    /// <summary>
    /// Applies baseline security response headers via indexer assignment (no duplicate header values).
    /// </summary>
    public static void ApplyDefaultSecurityHeaders(IHeaderDictionary headers, string[] corsOrigins)
    {
        // Use indexer assignment (never Append) so headers are never duplicated across middleware layers.
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        // OWASP Secure Headers: disable legacy XSS auditor explicitly rather than enabling "1; mode=block".
        headers["X-XSS-Protection"] = "0";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = DefaultPermissionsPolicy;
        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        // S0.9: Content Security Policy — prevents XSS at browser level.
        // form-action allows cross-origin POST for OAuth consent flow; SAML IdP POST binding
        // responses override this in OnStarting via IsSamlPostBindingHtmlResponse.
        var formAction =
            corsOrigins.Length > 0
                ? $"form-action 'self' {string.Join(' ', corsOrigins)}"
                : "form-action 'self'";

        headers["Content-Security-Policy"] =
            "default-src 'self'; "
            + "script-src 'self'; "
            + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
            + "font-src 'self' https://fonts.gstatic.com; "
            + "img-src 'self' data: blob:; "
            + "frame-ancestors 'none'; "
            + "base-uri 'self'; "
            + formAction;
    }

    /// <summary>
    /// Returns true when the response is a SAML IdP HTTP-POST binding auto-submit HTML document.
    /// </summary>
    public static bool IsSamlPostBindingHtmlResponse(HttpContext context)
    {
        if (context.Response.StatusCode != StatusCodes.Status200OK)
            return false;

        var contentType = context.Response.ContentType;
        if (
            string.IsNullOrWhiteSpace(contentType)
            || !contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        return SamlSsoPathRegex().IsMatch(path);
    }

    /// <summary>
    /// Builds the endpoint-scoped CSP allowing ITfoxtec SAML2 POST binding auto-submit to registered SP ACS URLs.
    /// </summary>
    public static string BuildSamlPostBindingCsp(bool isDevelopment)
    {
        // ITfoxtec Saml2PostBinding emits an auto-submitting HTML form to the registered SP's SamlAcsUrl.
        var formActionSchemes = isDevelopment ? "https: http:" : "https:";
        return "default-src 'none'; "
            + "script-src 'unsafe-inline'; "
            + "style-src 'unsafe-inline'; "
            + "frame-ancestors 'none'; "
            + "base-uri 'self'; "
            + $"form-action {formActionSchemes}";
    }
}
