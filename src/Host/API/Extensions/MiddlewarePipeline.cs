using System.Globalization;
using API.Middleware;
using AstraFlow.AspNetCore;
using Core.Infrastructure.Observability;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Localization;

namespace API.Extensions;

/// <summary>
/// Configures the HTTP middleware pipeline in the correct execution order.
///
/// ORDERING IS CRITICAL — middleware runs in the order registered:
///   1. Forwarded Headers (real client IP)
///   2. Global Exception Handler (catch-all)
///   3. Security Headers (HSTS, X-Frame-Options)
///   4. Correlation ID (request tracing)
///   5. Observability (OpenTelemetry enrichment)
///   6. HTTPS Redirect (production only)
///   7. Response Compression
///   8. Localization
///   9. Static Files (auth-gated, public asset classes only; see the /api/files branch below)
///  10. CORS
///  11. Rate Limiting
///  12. Response Caching + Cache Headers
///  13. Cookie Auth (httpOnly refresh token)
///  14. Authentication
///  15. CSRF Protection
///  16. Input Sanitization
///  17. Authorization
///  18. Must Change Password
///  19. Replay Protection
///  20. Tenant Context Validation
///  21. Background Jobs Dashboard (post-auth)
///  22. Field Projection
///  23. Request Logging (after auth — includes user info)
///  24. Health Check Endpoints
///  25. ETag
///  26. Controllers
///  27. Prometheus Metrics
///  28. SignalR Hubs
///  29. YARP Gateway
/// </summary>
public static class MiddlewarePipeline
{
    /// <summary>
    /// Configures all middleware in the correct order. Do NOT reorder without understanding dependencies.
    /// </summary>
    public static void ConfigureMiddlewarePipeline(
        this WebApplication app,
        IConfiguration configuration
    )
    {
        // S0.17: Forwarded Headers — MUST be the VERY FIRST middleware
        // Reads X-Forwarded-For from reverse proxies (Render, nginx) to get real client IP
        app.UseForwardedHeadersConfiguration();

        // S0.20: Global Exception Handler — ALL environments (prevents stack trace leakage)
        app.UseMiddleware<GlobalExceptionMiddleware>();

        // Configure the HTTP request pipeline
        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerConfiguration(configuration);

            // ── Dev-only: AstraFlow Diagnostics Endpoints ────────────────────
            // GET /diagnostics/astraflow     → full JSON report
            // GET /diagnostics/astraflow/md  → Markdown report (human-readable)
            // Controlled by AstraFlow:Diagnostics:EnableDiagnosticsEndpoint in appsettings.json
            var diagnosticsOpts = app
                .Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Core.Application.Diagnostics.ScripeAstraFlowDiagnosticsOptions>>()
                .Value;

            if (diagnosticsOpts.EnableDiagnosticsEndpoint)
            {
                app.MapGet(
                        "/diagnostics/astraflow",
                        (AstraFlow.Diagnostics.IAstraFlowDiagnosticsReporter reporter) =>
                            Results.Content(reporter.CreateJsonReport(), "application/json")
                    )
                    .ExcludeFromDescription(); // Hide from Swagger

                app.MapGet(
                        "/diagnostics/astraflow/md",
                        (AstraFlow.Diagnostics.IAstraFlowDiagnosticsReporter reporter) =>
                            Results.Content(reporter.CreateMarkdownReport(), "text/markdown")
                    )
                    .ExcludeFromDescription();

                app.MapAstraFlowDiagnostics();
                app.MapAstraFlowHealthSummary();
            }
        }

        // Security headers (HSTS, X-Frame-Options, etc.) - runs early (single HSTS registration)
        app.UseSecurityConfiguration(configuration);

        // Correlation ID for request tracing (all logs will include this ID)
        app.UseCorrelationId();

        // OpenTelemetry: enrich traces with platform module, tenant_id, user_id tags
        app.UseObservabilityMiddleware();

        // S0.17: HTTPS redirect — only in non-development (dev uses HTTP)
        if (!app.Environment.IsDevelopment())
        {
            app.UseHttpsRedirection();
        }

        // P0.1: Response Compression — must come before static files and response caching
        app.UseResponseCompression();

        // Request Localization (reads Accept-Language header to set culture)
        var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("ar") };
        app.UseRequestLocalization(
            new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture("en"),
                SupportedCultures = supportedCultures,
                SupportedUICultures = supportedCultures,
                RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()],
            }
        );

        // Serve all files from FileHost centrally under /api/files/
        var fileHostPath = Path.Combine(app.Environment.ContentRootPath, "FileHost");
        if (!Directory.Exists(fileHostPath))
        {
            Directory.CreateDirectory(fileHostPath);
        }

        // Ensure video MIME types are served correctly
        var contentTypeProvider =
            new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".mp4"] = "video/mp4";
        contentTypeProvider.Mappings[".webm"] = "video/webm";
        contentTypeProvider.Mappings[".ogg"] = "video/ogg";
        contentTypeProvider.Mappings[".mov"] = "video/quicktime";
        contentTypeProvider.Mappings[".svg"] = "image/svg+xml";

        // P0 fix: this middleware used to run unguarded here -- well before app.UseAuthentication()/
        // UseAuthorization() further down this pipeline -- and ASP.NET Core's static-file middleware
        // serves a matching file and short-circuits the request before those later middlewares (and
        // before MVC/controllers) ever run. That meant every file under FileHost -- including
        // "private/sensitive" local-disk-only schemes (pdf, document) and, in the default/dev
        // BlobStorage:Provider=Local configuration, profile/user avatar images -- was reachable by a
        // fully unauthenticated caller with no [Authorize]/[PermissionRequired]/tenant check at all.
        // Reordering the WHOLE pipeline to move Authentication ahead of CORS/Cloudflare-origin-
        // verification/rate-limiting would be a much larger, riskier change (those have their own
        // documented ordering dependencies above) -- instead, gate only this route with its own
        // ad-hoc authentication check using the same default JWT bearer scheme the rest of the app
        // relies on. CORS preflight (OPTIONS) is exempt since it carries no file content and typically
        // carries no Authorization header either.
        //
        // Authentication alone is NOT authorization, though, and this branch has no ownership
        // check of any kind: it serves whatever file sits at the requested path. Filenames are
        // not secrets either -- an avatar is stored as "{user.Username}.webp"
        // (ImageService/UpdateUserAvatarCommandHandler) -- so every tenant-owned scheme served
        // here was readable by any authenticated caller of any tenant who guessed the path.
        // Only asset classes that are public by design stay on this route. Avatars, documents,
        // pdfs, videos, generic uploads and email attachments are reachable exclusively through
        // GET /api/v1/downloads/{*filePath}, which resolves the path back to its MediaFile row
        // through the tenant-filtered DbContext (CanAccessFileQuery) before streaming a byte.
        // That is already the route the frontend uses for every one of them, via
        // use-resolved-file-url.ts / media-session.service.ts -- a native <img>/<video> tag can
        // never attach the Bearer header this branch requires, so nothing renders off it today.
        // Anything outside this list gets the same bare 404 an unknown path gets, so the
        // response never confirms whether a file is actually there.
        string[] publiclyServableFilePrefixes =
        [
            "/api/files/tenant-logos", // login-page branding, already public by design
            "/api/files/email-images", // embedded in outbound email bodies
        ];

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/api/files"),
            branch =>
                branch
                    .Use(
                        async (context, next) =>
                        {
                            if (HttpMethods.IsOptions(context.Request.Method))
                            {
                                await next();
                                return;
                            }

                            if (
                                !HttpMethods.IsGet(context.Request.Method)
                                && !HttpMethods.IsHead(context.Request.Method)
                            )
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            var isPubliclyServable = Array.Exists(
                                publiclyServableFilePrefixes,
                                prefix =>
                                    context.Request.Path.StartsWithSegments(
                                        prefix,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                            );

                            if (!isPubliclyServable)
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            var rawPath = context.Request.Path.Value ?? string.Empty;
                            if (
                                rawPath.Contains("..", StringComparison.Ordinal)
                                || rawPath.Contains('\\', StringComparison.Ordinal)
                                || rawPath.Contains('\0', StringComparison.Ordinal)
                                || !contentTypeProvider.TryGetContentType(rawPath, out var mimeType)
                                || !mimeType.StartsWith(
                                    "image/",
                                    StringComparison.OrdinalIgnoreCase
                                )
                            )
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            await next();
                        }
                    )
                    .UseStaticFiles(
                        new StaticFileOptions
                        {
                            FileProvider =
                                new Microsoft.Extensions.FileProviders.PhysicalFileProvider(
                                    fileHostPath
                                ),
                            RequestPath = "/api/files",
                            ContentTypeProvider = contentTypeProvider,
                            // S0.13: Removed ServeUnknownFileTypes — only known MIME types served
                            OnPrepareResponse = ctx =>
                            {
                                ctx.Context.Response.Headers["Cross-Origin-Resource-Policy"] =
                                    "cross-origin";

                                if (
                                    ctx.File.Name.EndsWith(
                                        ".svg",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                                {
                                    ctx.Context.Response.Headers["Content-Security-Policy"] =
                                        "default-src 'none'; style-src 'unsafe-inline'; sandbox";
                                }
                            },
                        }
                    )
        );

        // Use environment-aware CORS policy
        app.UseCorsConfiguration(app.Environment);

        // Cloudflare origin verification — runs AFTER CORS (so preflights are handled) and
        // BEFORE rate limiting / auth / controllers. In production, rejects any non-health
        // request that did not transit Cloudflare (missing/invalid origin secret → 403).
        // Marks verified requests so the geo resolver may trust CF/proxy headers. Fail-closed.
        app.UseCloudflareOriginVerification();

        // Response caching (only for anonymous GET/HEAD requests without auth headers/cookies)
        app.UseWhen(
            ctx =>
                (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
                && !ctx.Request.Headers.ContainsKey("Authorization")
                && !ctx.Request.Headers.ContainsKey("Cookie")
                && !ctx.Request.Headers.ContainsKey("X-API-Key"),
            branch => branch.UseResponseCaching()
        );

        // Cache Headers
        app.UseMiddleware<CacheHeadersMiddleware>();

        // P5.2: httpOnly cookie middleware — intercepts auth responses to set refresh token as httpOnly cookie
        app.UseCookieAuth();

        app.UseAuthentication();

        // X-API-Key runs AFTER UseAuthentication() so the ApiKey principal is not overwritten.
        app.UseMiddleware<ApiKeyUsageMiddleware>();

        // Rate Limiting middleware runs after authentication & API key resolution so per-user/tenant partitions are populated
        app.UseRateLimitingConfiguration(configuration);

        // S0.15: CSRF protection — validates double-submit cookie on all mutations
        app.UseCsrfProtection();

        // S0.18: Input sanitization — strips HTML tags from JSON string values
        app.UseInputSanitization();

        // Global Trusted CIDR allowlist enforcement across ALL backend modules
        app.UseMiddleware<TrustedCidrEnforcementMiddleware>();

        // S0.21: Force password change enforcement — blocks all API requests except
        // change-password/principal/refresh/logout when JWT contains the "mcp" claim
        app.UseMiddleware<MustChangePasswordMiddleware>();

        // Validate tenant context switching permission (returns 403 if unauthorized) BEFORE
        // RequireMfaEnrollmentMiddleware and UseAuthorization() so standing TenantMembership
        // and target-tenant MFA rules evaluate against the resolved X-Tenant-Context.
        app.UseTenantContextValidation();

        // Mandatory 2FA enrollment wall — enforces "mfa_enroll=true" and target-tenant MFA policy
        app.UseMiddleware<RequireMfaEnrollmentMiddleware>();

        app.UseAuthorization();

        // Background Jobs Dashboard (/hangfire) & recurring job registration — MUST run AFTER
        // UseAuthentication() and UseAuthorization() so HangfireDashboardAuthorizationFilter sees the authenticated SuperOperational user.
        app.UseBackgroundJobsConfiguration(configuration);
        app.RegisterRecurringJobs(configuration);

        // P6.3: Request replay protection (timestamp + nonce validation)
        app.UseReplayProtection();

        // Unified idempotency header extraction (Idempotency-Key / X-Idempotency-Key) and replay signaling
        app.UseIdempotencyContext();

        // Request logging for audit trail (outer to ETagMiddleware so 304 responses log as 304)
        app.UseRequestLogging();

        // ETag middleware wraps FieldProjectionMiddleware so ETags hash the projected FLS body
        // and never leak hashes of restricted fields.
        app.UseMiddleware<ETagMiddleware>();

        // Filter sensitive fields from responses based on user role
        app.UseMiddleware<FieldProjectionMiddleware>();

        app.MapHealthCheckEndpoints();

        app.MapControllers();

        // OpenTelemetry: Prometheus scrape endpoint (Grafana/Prometheus pulls metrics from here)
        // Only map when metrics are enabled — MeterProvider is not registered otherwise
        var observabilityOptions =
            configuration.GetSection(ObservabilityOptions.SectionName).Get<ObservabilityOptions>()
            ?? new ObservabilityOptions();
        if (observabilityOptions.EnableMetrics)
        {
            app.MapPrometheusScrapingEndpoint("/metrics")
                .RequireAuthorization("PlatformUserPolicy");
        }

        // SignalR Hubs (after auth middleware so JWT tokens are validated)
        app.MapSignalRHubs();

        // YARP Reverse Proxy (only maps routes in Microservice mode)
        app.UseGatewayConfiguration(configuration);
    }
}
