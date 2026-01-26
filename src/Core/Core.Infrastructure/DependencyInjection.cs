using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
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
    public static IServiceCollection AddCoreInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register UnitOfWork
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Register AuditableEntityInterceptor
        services.AddScoped<AuditableEntityInterceptor>();

        // Register ID Encryption Service
        services.Configure<IdEncryptionOptions>(
            configuration.GetSection(IdEncryptionOptions.SectionName));
        services.AddSingleton<IIdEncryptionService, IdEncryptionService>();

        return services;
    }
}
