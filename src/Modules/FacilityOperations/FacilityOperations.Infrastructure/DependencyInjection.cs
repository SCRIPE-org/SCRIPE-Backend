using Core.Domain.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using FacilityOperations.Application;
using FacilityOperations.Application.Abstractions;
using FacilityOperations.Domain.Interfaces;
using FacilityOperations.Infrastructure.BackgroundJobs;
using FacilityOperations.Infrastructure.CrossModule;
using FacilityOperations.Infrastructure.Providers;
using FacilityOperations.Infrastructure.Persistence;
using FacilityOperations.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FacilityOperations.Infrastructure;

/// <summary>
/// FacilityOperations module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add FacilityOperations module services
    /// </summary>
    public static IServiceCollection AddFacilityOperationsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Application services (mapping rules)
        services.AddFacilityOperationsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            FacilityOperationsDbContext,
            SqlServerFacilityOperationsDbContext,
            OracleFacilityOperationsDbContext,
            PostgreSqlFacilityOperationsDbContext
        >(configuration, "FacilityOperations");

        // Register FacilityOperations context in the outbox processing registry
        services.AddOutboxProcessing<FacilityOperationsDbContext>();

        // Register UnitOfWork for FacilityOperations context
        services.AddScoped<IFacilityOperationsUnitOfWork, FacilityOperationsUnitOfWork>();

        // Register repositories
        services.AddScoped<IVenueProfileRepository, VenueProfileRepository>();
        services.AddScoped<IFacilityRepository, FacilityRepository>();
        services.AddScoped<IFacilityResourceProfileRepository, FacilityResourceProfileRepository>();

        // Cross-module read contract consumed by ResourceSchedulingBooking (mandatory
        // dependency, D-25 fail-closed posture — no permissive no-op default).
        services.AddScoped<IFacilityResourceProfileReader, FacilityResourceProfileReader>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<FacilityOperationsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<FacilityOperationsSoftDeleteCleanupJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new FacilityOperationsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, FacilityOperationsModuleSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, FacilityOperationsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, FacilityOperationsMenuProvider>();

        return services;
    }
}

/// <summary>
/// FacilityOperations module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class FacilityOperationsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("FacilityOperations", "/api/v1/venue-profiles", "1.0");
    }
}
