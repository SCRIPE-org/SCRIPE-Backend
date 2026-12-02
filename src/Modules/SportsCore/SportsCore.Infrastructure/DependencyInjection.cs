using Core.Application.Abstractions.Seeding;
using Core.Application.Abstractions.Sports;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SportsCore.Application;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence.Seeding;
using SportsCore.Infrastructure.Providers;
using SportsCore.Infrastructure.Services;

namespace SportsCore.Infrastructure;

/// <summary>
/// Dependency injection registration for the SportsCore Shared Kernel module.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers SportsCore Application services, multi-provider persistence, outbox audit processing,
    /// cross-module contract, seeder, module registration, and permission/feature providers.
    /// </summary>
    public static IServiceCollection AddSportsCoreModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddSportsCoreApplication();

        services.AddModuleMultiProviderDatabase<
            SportsCoreDbContext,
            SqlServerSportsCoreDbContext,
            OracleSportsCoreDbContext,
            PostgreSqlSportsCoreDbContext
        >(configuration, "SportsCore");

        services.AddOutboxProcessing<SportsCoreDbContext>();

        services.AddScoped<ISportsCoreContract, SportsCoreContract>();

        services.AddSingleton<IModuleRegistration>(new SportsCoreModuleRegistration());
        services.AddSingleton<IModuleSeeder, SportsCoreModuleSeeder>();
        services.AddSingleton<IModuleFeatureProvider, SportsCoreFeatureProvider>();
        services.AddSingleton<IModulePermissionProvider, SportsCorePermissionProvider>();

        return services;
    }
}
