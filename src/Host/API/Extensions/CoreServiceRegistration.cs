
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Infrastructure;
using Core.Infrastructure.Observability;
using Core.Infrastructure.Storage;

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
        var args = Environment.GetCommandLineArgs();
        var isCliSeedMode = Array.Exists(
            args,
            arg => arg.StartsWith("--seed", StringComparison.OrdinalIgnoreCase)
        );

        if (builder.Environment.IsProduction() &&
            !isCliSeedMode &&
            !string.Equals(
                builder.Configuration["Cache:Mode"],
                "Redis",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production requires Cache:Mode=Redis for cross-instance replay protection; " +
                "in-memory cache is limited to local and test environments.");
        }

        // Register API project generated handlers and metadata
        builder.Services.AddAstraFlowGeneratedMediatorRegistrations();
        builder.Services.AddAstraFlowGeneratedMapperMetadata();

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

        // OpenTelemetry Observability (tracing, metrics, log correlation)
        builder.Services.AddScripeObservability(builder.Configuration);
        builder.Services.AddCoreInfrastructure(builder.Configuration);

        // Blob Storage Abstraction (Phase 10) — Local, Azure, S3 or MinIO by config
        builder.Services.AddBlobStorage(builder.Configuration);
    }
}
