using API.Middleware;
using AstraFlow.AspNetCore;
using AstraFlow.OpenTelemetry;
using Core.Infrastructure;
using Core.Infrastructure.Observability;
using Core.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace API.Extensions;

/// <summary>
/// Registers core platform services that are always required regardless of which module is active:
/// Infrastructure, Observability, CORS, Rate Limiting, Swagger, Forwarded Headers, Blob Storage.
/// </summary>
public static class CoreServiceRegistration
{
    /// <summary>
    /// Registers all core platform services into the DI container.
    /// </summary>
    public static void RegisterCoreServices(this WebApplicationBuilder builder)
    {
        // Generated mediator registrations and mapper metadata are added by
        // AddCoreApplication after ModuleRegistration supplies this server role's
        // active assembly markers. That keeps generated registrations complete and
        // ensures AstraFlow diagnostics snapshots the final registrations.

        // Add Services (Serilog, Versioning, Controllers)
        builder.Services.AddInfrastructureServices(builder);

        // S0.17: Forwarded Headers — makes RemoteIpAddress return real client IP behind reverse proxies
        builder.Services.AddForwardedHeadersConfiguration(builder.Configuration);

        // Add CORS Configuration (Development vs Production policies)
        builder.Services.AddCorsConfiguration(builder.Configuration);

        // Add Rate Limiting (DDoS, Per-IP, Login protection)
        builder.Services.AddRateLimitingConfiguration(builder.Configuration);

        // Swagger Configuration
        builder.Services.AddSwaggerConfiguration(builder.Configuration);

        // OpenTelemetry Observability (tracing, metrics, log correlation)
        builder.Services.AddScripeObservability(builder.Configuration);
        builder.Services.AddAstraFlowOpenTelemetry(options =>
        {
            options.Enabled = true;
            options.IncludeOperationTypeNames = false; // Protects against high-cardinality label explosion
            options.IncludeExceptionTypeNames = false; // Keep exception type labels out of telemetry cardinality.
        });
        builder.Services.AddAstraFlowAspNetCore(options =>
        {
            options.DiagnosticsEndpointPath = "/diagnostics/astraflow/summary";
            options.HealthSummaryPath = "/diagnostics/astraflow/health";
            options.IncludeDiagnosticsFindings = false;
        });
        builder.Services.AddCoreInfrastructure(builder.Configuration, builder.Environment);

        // Shared encrypted ASP.NET Core Data Protection key-ring (multi-replica safe)
        builder.Services.AddScripeDataProtection(builder.Configuration, builder.Environment);

        // Blob Storage Abstraction (Phase 10) — Local, Azure, S3 or MinIO by config
        builder.Services.AddBlobStorage(builder.Configuration);

        // SEC-RELAY-01: First-party custom-domain session relay authenticator
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<SessionRelayAuthenticator>();
    }
}
