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

        // Add basic API services
        services.AddControllers();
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
