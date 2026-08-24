
using System.Text.Json.Serialization;
using API.Serialization;
using Asp.Versioning;
using Serilog;
using Serilog.Sinks.Grafana.Loki;

namespace API.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        WebApplicationBuilder builder
    )
    {
        // Configure Serilog with enrichment + optional Loki sink
        builder.Host.UseSerilog((context, loggerConfig) =>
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
                        new LokiLabel { Key = "environment", Value = context.HostingEnvironment.EnvironmentName },
                    ],
                    propertiesAsLabels: ["Application", "CorrelationId", "TenantId", "ModuleTag"]
                );
            }
        });

        // Add basic API services — serialize enums as strings (e.g. "User" not 0)
        var mvcBuilder = services
            .AddControllers(options =>
            {
                options.Filters.Add<API.Filters.RestrictedFieldsAuthorizationFilter>();
                options.Filters.Add<Core.Infrastructure.Security.InternalServiceOnlyFilter>();
                options.Conventions.Add(
                    new Microsoft.AspNetCore.Mvc.ApplicationModels.RouteTokenTransformerConvention(
                        new SlugifyParameterTransformer()
                    )
                );
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(
                    new CustomFields.Application.DTOs.CustomFieldScopeJsonConverter());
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
        mvcBuilder.PartManager.FeatureProviders.Add(new ModuleControllerFeatureProvider(builder.Configuration));
        services.AddEndpointsApiExplorer();

        // API Versioning
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        // CORS is now configured in CorsConfiguration.cs
        // Call: services.AddCorsConfiguration(configuration);

        // Register Field-Level Security services
        services.AddScoped<
            API.Filters.IRestrictedFieldsResolver,
            API.Filters.RestrictedFieldsResolver
        >();

        // Register EncryptedGuidModelBinder for MVC model binding resolution
        services.AddScoped<EncryptedGuidModelBinder>();

        return services;
    }
}
