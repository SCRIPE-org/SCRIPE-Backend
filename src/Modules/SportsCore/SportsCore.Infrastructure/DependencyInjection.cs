using Core.Infrastructure.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SportsCore.Application;
using SportsCore.Application.Contracts;
using SportsCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Services;

namespace SportsCore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSportsCoreModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSportsCoreApplication();

        services.AddModuleMultiProviderDatabase<
            SportsCoreDbContext,
            SqlServerSportsCoreDbContext,
            OracleSportsCoreDbContext,
            PostgreSqlSportsCoreDbContext
        >(configuration, "SportsCore");

        services.AddScoped<ISportsCoreContract, SportsCoreContract>();

        return services;
    }
}
