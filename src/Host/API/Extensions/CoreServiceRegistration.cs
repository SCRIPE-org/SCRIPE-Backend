using AstraFlow.AspNetCore;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using AstraFlow.OpenTelemetry;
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
        // Register API host generated handlers and metadata explicitly from the current assembly.
        // This prevents CS0433/CS0121 multi-assembly collisions when multiple referenced modules
        // (e.g. Venue.Application, Identity.Application) also reference AstraFlow.Generators.
        var hostAssembly = typeof(CoreServiceRegistration).Assembly;

        var mediatorRegType = hostAssembly.GetType(
            "AstraFlow.Mediator.AstraFlowGeneratedMediatorRegistration"
        );
        mediatorRegType
            ?.GetMethod("AddAstraFlowGeneratedMediatorRegistrations", [typeof(IServiceCollection)])
            ?.Invoke(null, [builder.Services]);

        var mapperMetaType = hostAssembly.GetType(
            "AstraFlow.Mapper.AstraFlowGeneratedMapperMetadataRegistration"
        );
        mapperMetaType
            ?.GetMethod("AddAstraFlowGeneratedMapperMetadata", [typeof(IServiceCollection)])
            ?.Invoke(null, [builder.Services]);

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
            options.IncludeExceptionTypeNames = true;
        });
        builder.Services.AddAstraFlowAspNetCore(options =>
        {
            options.DiagnosticsEndpointPath = "/diagnostics/astraflow/summary";
            options.HealthSummaryPath = "/diagnostics/astraflow/health";
            options.IncludeDiagnosticsFindings = false;
        });
        builder.Services.AddCoreInfrastructure(builder.Configuration, builder.Environment);

        // Blob Storage Abstraction (Phase 10) — Local, Azure, S3 or MinIO by config
        builder.Services.AddBlobStorage(builder.Configuration);
    }
}
