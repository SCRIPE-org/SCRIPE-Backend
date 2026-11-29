using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using SportsCore.Application.Services;

namespace SportsCore.Application;

/// <summary>
/// Dependency injection registration for the SportsCore Application layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers SportsCore Application entity-type catalog and existence services.
    /// </summary>
    public static IServiceCollection AddSportsCoreApplication(this IServiceCollection services)
    {
        services.AddSingleton<IEntityTypeCatalog, SportsCoreEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, SportsCoreEntityExistenceChecker>();

        return services;
    }
}
