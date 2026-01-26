using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure;

/// <summary>
/// Extension methods for registering Core.Infrastructure services
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Core Infrastructure services to the DI container
    /// </summary>
    public static IServiceCollection AddCoreInfrastructure(this IServiceCollection services)
    {
        // Register UnitOfWork
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Register AuditableEntityInterceptor
        services.AddScoped<AuditableEntityInterceptor>();

        return services;
    }
}
