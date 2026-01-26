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
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
        });

        // CORS
        services.AddCors(options =>
        {
            options.AddPolicy(
                "AllowAll",
                b => b.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()
            );
        });

        return services;
    }
}
