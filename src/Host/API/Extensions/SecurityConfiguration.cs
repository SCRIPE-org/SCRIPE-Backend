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
public static class SecurityConfiguration
{
    /// <summary>
    /// Add security middleware to the application pipeline.
    /// Should be called early in the pipeline.
    /// </summary>
    public static IApplicationBuilder UseSecurityConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings =
            configuration.GetSection(SecuritySettings.SectionName).Get<SecuritySettings>()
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
                    // Prevent MIME type sniffing
                    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");

                    // Prevent clickjacking
                    context.Response.Headers.Append("X-Frame-Options", "DENY");

                    // XSS protection (legacy, but still useful)
                    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");

                    // Referrer policy
                    context.Response.Headers.Append(
                        "Referrer-Policy",
                        "strict-origin-when-cross-origin"
                    );

                    // Permissions policy (disable sensitive features)
                    context.Response.Headers.Append(
                        "Permissions-Policy",
                        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()"
                    );

                    // S0.9: Content Security Policy — prevents XSS at browser level
                    // form-action must allow cross-origin POST for OAuth consent flow
                    // (frontend submits consent form to backend /connect/authorize)
                    // Origins are read from Cors:AllowedOrigins in appsettings.json — no hardcoding.
                    var config = context.RequestServices.GetRequiredService<IConfiguration>();
                    var corsOrigins =
                        config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
                    var formAction =
                        corsOrigins.Length > 0
                            ? $"form-action 'self' {string.Join(' ', corsOrigins)}"
                            : "form-action 'self'";

                    context.Response.Headers.Append(
                        "Content-Security-Policy",
                        "default-src 'self'; "
                            + "script-src 'self'; "
                            + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
                            + "font-src 'self' https://fonts.gstatic.com; "
                            + "img-src 'self' data: blob:; "
                            + "frame-ancestors 'none'; "
                            + "base-uri 'self'; "
                            + formAction
                    );

                    await next();
                }
            );
        }

        return app;
    }
}
