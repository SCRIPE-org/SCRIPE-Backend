using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using API.Extensions;
using API.GraphQL;
using API.Health;
using API.Middleware;
using Core.Application;
using Core.Infrastructure;
using Core.Infrastructure.Observability;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using Entitlements.Infrastructure;
using Identity.Application;
using Identity.Infrastructure;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.ResponseCompression;
using OpenTelemetry.Exporter;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// P2.6: Kestrel server limits — defense against oversized uploads and connection exhaustion
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 55 * 1024 * 1024; // 55 MB (supports 50MB video upload)
    options.Limits.MaxConcurrentConnections = 1000;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
});

// S0.8: Secrets provider chain — override priority: UserSecrets > EnvVars > Secrets.json > appsettings.json
var brandingEnvPrefix = builder.Configuration["Branding:EnvironmentPrefix"] ?? "NEXORA_";
builder
    .Configuration.AddJsonFile("appsettings.Secrets.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables(brandingEnvPrefix);
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

// S0.16: Validate production secrets — crashes at startup if placeholder secrets detected
builder.ValidateProductionSecrets();

// Add Services (Serilog, Versioning, Controllers)
builder.Services.AddInfrastructureServices(builder);

// S0.17: Forwarded Headers — makes RemoteIpAddress return real client IP behind reverse proxies
builder.Services.AddForwardedHeadersConfiguration();

// Add CORS Configuration (Development vs Production policies)
builder.Services.AddCorsConfiguration(builder.Configuration);

// Add Rate Limiting (DDoS, Per-IP, Login protection)
builder.Services.AddRateLimitingConfiguration(builder.Configuration);

// Swagger Configuration
builder.Services.AddSwaggerConfiguration(builder.Configuration);

// ═══════════════════════════════════════════════════════════
// Module Registration (conditional in microservice mode)
// MODULE_NAME env var controls which module loads:
//   - Not set / empty → Monolith: all modules load
//   - "Gateway"       → No modules (YARP proxy only)
//   - "Identity"      → Identity module only
//   - "Inventory"     → Inventory module only
//   - "Orders"        → Orders module only
// ═══════════════════════════════════════════════════════════
var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
var isMonolith = string.IsNullOrEmpty(moduleName);
var isGateway = moduleName.Equals("Gateway", StringComparison.OrdinalIgnoreCase);

// Core Infrastructure: always register (ICurrentUser, Audit, Cache, etc.)
// This was previously called inside AddIdentityModule — now independent

// Initialize platform diagnostics with branding (must be before AddNexoraObservability)
var brandingServiceName = builder.Configuration["Branding:ServiceName"] ?? "NEXORA";
var brandingMetricsPrefix = builder.Configuration["Branding:MetricsPrefix"] ?? "nexora";
NexoraDiagnostics.Initialize(brandingServiceName, brandingMetricsPrefix);

// OpenTelemetry Observability (tracing, metrics, log correlation)
builder.Services.AddNexoraObservability(builder.Configuration);
builder.Services.AddCoreInfrastructure(builder.Configuration);

// Blob Storage Abstraction (Phase 10) — Local, Azure, S3 or MinIO by config
builder.Services.AddBlobStorage(builder.Configuration);

// Collect MediatR assembly markers for active modules
var mediatRAssemblies = new List<Type>();

if (isMonolith || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase))
{
    mediatRAssemblies.Add(typeof(global::Identity.Application.DependencyInjection));
    builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);
}

if (isMonolith || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase))
{
    mediatRAssemblies.Add(typeof(Entitlements.Application.DependencyInjection));
    mediatRAssemblies.Add(typeof(Entitlements.Infrastructure.DependencyInjection)); // Billing handlers live in Infrastructure (DbContext access)
    builder.Services.AddEntitlementsModule(builder.Configuration);
}

// Register Core Application (MediatR, Behaviors, Domain Events, Caching)
builder.Services.AddCoreApplication(mediatRAssemblies.ToArray());

// Health Checks
builder.Services.AddHealthCheckConfiguration();

// Background Jobs (Hangfire-ready, see comments in BackgroundJobsConfiguration.cs)
builder.Services.AddBackgroundJobsConfiguration(builder.Configuration);

// SignalR for real-time audit event broadcasting
builder.Services.AddSignalRConfiguration();

// YARP Reverse Proxy Gateway (only active in Microservice mode)
builder.Services.AddGatewayConfiguration(builder.Configuration);

// GraphQL Gateway (HotChocolate) — ecosystem queries and mutations
builder.Services.AddGraphQLConfiguration();

// Response caching (required by [ResponseCache(VaryByQueryKeys = ...)] on controllers)
builder.Services.AddResponseCaching();

// P5.2: CookieAuth options for httpOnly refresh token middleware
builder.Services.Configure<CookieAuthOptions>(options =>
{
    // Defaults are set in CookieAuthOptions class — override here if needed
});

// P0.1: Response Compression — Brotli (primary) + Gzip (fallback)
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
        new[]
        {
            "application/json",
            "text/plain",
            "text/css",
            "application/javascript",
            "text/html",
        }
    );
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o =>
    o.Level = CompressionLevel.Optimal
);
builder.Services.Configure<GzipCompressionProviderOptions>(o =>
    o.Level = CompressionLevel.SmallestSize
);

// Audit options (controls GET request logging per environment)
builder.Services.Configure<Core.Application.Options.AuditOptions>(
    builder.Configuration.GetSection("AuditOptions")
);

var app = builder.Build();

// CLI Seed Mode: nexora db seed → dotnet run -- --seed
// Runs all registered IModuleSeeder instances and exits without starting the web server.
if (app.ShouldRunSeeders(args))
{
    await app.RunSeedersAsync(args);
    return;
}

// Auto-register all modules in the ModuleRegistry
var moduleRegistry =
    app.Services.GetRequiredService<Core.Infrastructure.Architecture.ModuleRegistry>();
foreach (
    var registration in app.Services.GetServices<Core.Infrastructure.Architecture.IModuleRegistration>()
)
{
    registration.Register(moduleRegistry);
}

// S0.17: Forwarded Headers — MUST be the VERY FIRST middleware
// Reads X-Forwarded-For from reverse proxies (Render, nginx) to get real client IP
app.UseForwardedHeadersConfiguration();

// S0.20: Global Exception Handler — ALL environments (prevents stack trace leakage)
app.UseMiddleware<GlobalExceptionMiddleware>();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwaggerConfiguration(builder.Configuration);
}
else
{
    // S0.17: HSTS for production/staging
    app.UseHsts();
}

// Security headers (HSTS, X-Frame-Options, etc.) - runs early
app.UseSecurityConfiguration(builder.Configuration);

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
var fileHostPath = Path.Combine(builder.Environment.ContentRootPath, "FileHost");
if (!Directory.Exists(fileHostPath))
{
    Directory.CreateDirectory(fileHostPath);
}

// Ensure video MIME types are served correctly
var contentTypeProvider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".mp4"] = "video/mp4";
contentTypeProvider.Mappings[".webm"] = "video/webm";
contentTypeProvider.Mappings[".ogg"] = "video/ogg";
contentTypeProvider.Mappings[".mov"] = "video/quicktime";
contentTypeProvider.Mappings[".svg"] = "image/svg+xml";

app.UseStaticFiles(
    new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(fileHostPath),
        RequestPath = "/api/files",
        ContentTypeProvider = contentTypeProvider,
        // S0.13: Removed ServeUnknownFileTypes — only known MIME types served
    }
);

// Use environment-aware CORS policy
app.UseCorsConfiguration(app.Environment);

// Background Jobs Dashboard (accessible at /hangfire)
app.UseBackgroundJobsConfiguration(builder.Configuration);

// Register recurring jobs (hard delete cleanup, etc.)
app.RegisterRecurringJobs(builder.Configuration);

// Rate Limiting middleware
app.UseRateLimitingConfiguration(builder.Configuration);

// Response caching (supports VaryByQueryKeys in [ResponseCache] attributes)
app.UseResponseCaching();

// Cache Headers
app.UseMiddleware<CacheHeadersMiddleware>();

// P5.2: httpOnly cookie middleware — intercepts auth responses to set refresh token as httpOnly cookie
app.UseCookieAuth();

app.UseAuthentication();

// S0.15: CSRF protection — validates double-submit cookie on all mutations
app.UseCsrfProtection();

// S0.18: Input sanitization — strips HTML tags from JSON string values
app.UseInputSanitization();

app.UseAuthorization();

// P6.3: Request replay protection (timestamp + nonce validation)
app.UseReplayProtection();

// Validate tenant context switching permission (returns 403 if unauthorized)
app.UseTenantContextValidation();

// Filter sensitive fields from responses based on user role
app.UseMiddleware<FieldProjectionMiddleware>();

// Request logging for audit trail (after auth so we have user info)
app.UseRequestLogging();

app.MapHealthCheckEndpoints();

// ETag middleware (wraps controller execution)
app.UseMiddleware<ETagMiddleware>();

app.MapControllers();

// OpenTelemetry: Prometheus scrape endpoint (Grafana/Prometheus pulls metrics from here)
app.MapPrometheusScrapingEndpoint("/metrics");

// SignalR Hubs (after auth middleware so JWT tokens are validated)
app.MapSignalRHubs();

// YARP Reverse Proxy (only maps routes in Microservice mode)
app.UseGatewayConfiguration(builder.Configuration);

// GraphQL endpoint (HotChocolate — /api/graphql)
app.MapGraphQL("/api/graphql");

app.Run();
