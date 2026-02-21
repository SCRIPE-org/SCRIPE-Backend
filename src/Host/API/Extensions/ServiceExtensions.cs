using System.Text.Json.Serialization;
using API.Serialization;
using Asp.Versioning;
using Serilog;

namespace API.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        WebApplicationBuilder builder
    )
    {
        // Configure Serilog
        builder.Host.UseSerilog(
            (context, config) => config.ReadFrom.Configuration(context.Configuration)
        );

        // Add basic API services — serialize enums as strings (e.g. "User" not 0)
        var mvcBuilder = services
            .AddControllers(options =>
            {
                options.Filters.Add<API.Filters.RestrictedFieldsAuthorizationFilter>();
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                // P1.9: Register source-generated serialization metadata for hot DTOs
                options.JsonSerializerOptions.TypeInfoResolverChain.Insert(
                    0,
                    AppJsonContext.Default
                );
            });

        // Module isolation: filter controllers by MODULE_NAME env var
        // - Monolith (no env var): all controllers load
        // - Gateway: no controllers (YARP proxy only)
        // - Identity/Inventory/Orders: only that module's controllers
        mvcBuilder.PartManager.FeatureProviders.Add(new ModuleControllerFeatureProvider());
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

        return services;
    }
}
