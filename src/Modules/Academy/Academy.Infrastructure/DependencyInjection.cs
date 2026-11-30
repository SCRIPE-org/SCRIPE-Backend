using Academy.Application;
using Academy.Application.Abstractions;
using Academy.Application.Security;
using Academy.Infrastructure.BackgroundJobs;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Providers;
using Academy.Infrastructure.Security;
using Academy.Infrastructure.Services;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Infrastructure;

/// <summary>
/// Academy module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Academy module services
    /// </summary>
    public static IServiceCollection AddAcademyModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddAcademyApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            AcademyDbContext,
            SqlServerAcademyDbContext,
            OracleAcademyDbContext,
            PostgreSqlAcademyDbContext
        >(configuration, "Academy");

        // Register Academy context in the outbox processing and 3-TX idempotency receipt registries
        services.AddOutboxProcessing<AcademyDbContext>();
        services.AddModuleReceiptContext<AcademyDbContext>("Academy");

        // Register UnitOfWork for Academy context
        services.AddScoped<IAcademyUnitOfWork, AcademyUnitOfWork>();

        // Register typed Academy repository and scope guards
        services.AddScoped(typeof(IAcademyRepository<>), typeof(AcademyRepository<>));
        services.AddScoped<IAcademyAssignmentScopeGuard, AcademyAssignmentScopeGuard>();
        services.AddScoped<ITrainingSessionStore, TrainingSessionStore>();
        services.AddScoped<ISessionAttendanceStore, SessionAttendanceStore>();
        services.AddScoped<IAthleteNumberGenerator, AthleteNumberGenerator>();

        services.AddScoped<
            ISessionLifecycleNotificationService,
            SessionLifecycleNotificationService
        >();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<AcademySoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<AcademySoftDeleteCleanupJob>()
        );

        // Register session start reminder background job
        services.AddScoped<SessionStartReminderJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<SessionStartReminderJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new AcademyModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, AcademyModuleSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, AcademyPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, AcademyMenuProvider>();

        return services;
    }
}

/// <summary>
/// Academy module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class AcademyModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Academy", "/api/v1/academy", "1.0");
    }
}
