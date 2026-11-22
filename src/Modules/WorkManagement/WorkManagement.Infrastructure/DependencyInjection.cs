using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkManagement.Application;
using WorkManagement.Application.Abstractions;
using WorkManagement.Domain.Interfaces;
using WorkManagement.Infrastructure.BackgroundJobs;
using WorkManagement.Infrastructure.Persistence;
using WorkManagement.Infrastructure.Persistence.Repositories;
using WorkManagement.Infrastructure.Providers;

namespace WorkManagement.Infrastructure;

/// <summary>
/// WorkManagement module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add WorkManagement module services
    /// </summary>
    public static IServiceCollection AddWorkManagementModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddWorkManagementApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            WorkManagementDbContext,
            SqlServerWorkManagementDbContext,
            OracleWorkManagementDbContext,
            PostgreSqlWorkManagementDbContext
        >(configuration, "WorkManagement");

        // Register WorkManagement context in the outbox processing registry
        services.AddOutboxProcessing<WorkManagementDbContext>();

        // Register WorkManagement context for durable idempotency receipts
        services.AddModuleReceiptContext<WorkManagementDbContext>("WorkManagement");

        // Register UnitOfWork for WorkManagement context
        services.AddScoped<IWorkManagementUnitOfWork, WorkManagementUnitOfWork>();

        // Register repositories
        services.AddScoped<IWorkItemRepository, WorkItemRepository>();

        // Register cross-module CRM follow-up task service (D5/B)
        services.AddScoped<
            Core.Application.Abstractions.Crm.ICrmFollowUpTaskService,
            Services.CrmFollowUpTaskService
        >();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<WorkManagementSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<WorkManagementSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new WorkManagementModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, WorkManagementModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.WorkManagementDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, WorkManagementPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, WorkManagementMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, WorkManagementFeatureProvider>();

        return services;
    }
}

/// <summary>
/// WorkManagement module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class WorkManagementModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("WorkManagement", "/api/v1/work-items", "1.0");
    }
}
