using System.Text.Json.Serialization;
using API.Serialization;
using Asp.Versioning;
using Serilog;
using Serilog.Sinks.Grafana.Loki;

namespace API.Extensions;

/// <summary>
/// Represents the ServiceExtensions type.
/// </summary>
public static class ServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        WebApplicationBuilder builder
    )
    {
        // Configure Serilog with enrichment + optional Loki sink
        builder.Host.UseSerilog(
            (context, loggerConfig) =>
            {
                loggerConfig
                    .ReadFrom.Configuration(context.Configuration)
                    .Enrich.FromLogContext()
                    .Enrich.WithMachineName()
                    .Enrich.WithEnvironmentName()
                    .Enrich.WithProperty("Application", "SCRIPE");

                // Loki sink — opt-in via configuration
                var lokiUrl = context.Configuration["Loki:Url"];
                if (!string.IsNullOrEmpty(lokiUrl))
                {
                    loggerConfig.WriteTo.GrafanaLoki(
                        lokiUrl,
                        labels:
                        [
                            new LokiLabel { Key = "app", Value = "scripe" },
                            new LokiLabel
                            {
                                Key = "environment",
                                Value = context.HostingEnvironment.EnvironmentName,
                            },
                        ],
                        propertiesAsLabels:
                        [
                            "Application",
                            "CorrelationId",
                            "TenantId",
                            "ModuleTag",
                        ]
                    );
                }
            }
        );

        // Add basic API services — serialize enums as strings (e.g. "User" not 0),
        // and ALL response properties as camelCase (the frontend TypeScript contracts are camelCase
        // throughout; without this, types NOT registered in AppJsonContext, such as
        // FieldVersionsResponse/FieldVersionSummary, serialized as PascalCase and the frontend
        // received undefined for every camelCase key access, silently breaking feature flows like
        // the option-set binding dialog's version resolution).
        var mvcBuilder = services
            .AddControllers(options =>
            {
                options.Filters.Add<API.Filters.RestrictedFieldsAuthorizationFilter>();
                options.Filters.Add<API.Filters.IdempotencyResultFilter>();
                options.Filters.Add<API.Filters.PaginationNormalizationFilter>();
                options.Filters.Add<Core.Infrastructure.Security.InternalServiceOnlyFilter>();
                options.Conventions.Add(
                    new Microsoft.AspNetCore.Mvc.ApplicationModels.RouteTokenTransformerConvention(
                        new SlugifyParameterTransformer()
                    )
                );
            })
            .AddJsonOptions(options =>
            {
                // Global camelCase — matches all frontend TypeScript response types. AppJsonContext's
                // own CamelCase attribute only covers the explicitly-listed hot-path DTOs; this
                // policy is the fallback for every other response type the source generator does not
                // own.
                options.JsonSerializerOptions.PropertyNamingPolicy = System
                    .Text
                    .Json
                    .JsonNamingPolicy
                    .CamelCase;
                options.JsonSerializerOptions.Converters.Add(
                    new CustomFields.Application.DTOs.CustomFieldScopeJsonConverter()
                );
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                // P1.9: Register source-generated serialization metadata for hot DTOs
                options.JsonSerializerOptions.TypeInfoResolverChain.Insert(
                    0,
                    AppJsonContext.Default
                );
            });

        // Module isolation: filter controllers by MODULE_NAME env var and configuration
        // - Monolith (no env var): all controllers load
        // - Gateway: no controllers (YARP proxy only)
        // - Identity/Inventory/Orders: only that module's controllers (or mapped ServerRoles)
        mvcBuilder.PartManager.FeatureProviders.Add(
            new ModuleControllerFeatureProvider(builder.Configuration)
        );
        services.AddEndpointsApiExplorer();

        // API Versioning
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        // CORS is now configured in CorsConfiguration.cs
        // Call: services.AddCorsConfiguration(configuration);

        // Register Field-Level Security services
        // (relocated from API.Filters into Core.Application so the write-path
        // FieldRestrictionEnforcementBehavior can consume the same resolver)
        services.AddScoped<
            Core.Application.Abstractions.IRestrictedFieldsResolver,
            Core.Application.Services.RestrictedFieldsResolver
        >();

        // Register EncryptedGuidModelBinder for MVC model binding resolution
        services.AddScoped<EncryptedGuidModelBinder>();

        // Register real ASP.NET Core v1 endpoint discovery for API key self-service docs
        services.AddSingleton<
            API.Services.IApiKeyEndpointDiscoveryService,
            API.Services.ApiKeyEndpointDiscoveryService
        >();

        return services;
    }
}
