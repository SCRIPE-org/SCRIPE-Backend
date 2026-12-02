using Analytics.Application;
using Analytics.Application.Abstractions;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Persistence;
using Analytics.Infrastructure.Persistence.Repositories;
using Analytics.Infrastructure.Providers;
using Analytics.Infrastructure.Recording;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Analytics.Infrastructure;

/// <summary>
/// Analytics module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Analytics module services
    /// </summary>
    public static IServiceCollection AddAnalyticsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddAnalyticsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            AnalyticsDbContext,
            SqlServerAnalyticsDbContext,
            OracleAnalyticsDbContext,
            PostgreSqlAnalyticsDbContext
        >(configuration, "Analytics");

        // Register Analytics context in the outbox processing registry
        services.AddOutboxProcessing<AnalyticsDbContext>();

        // Register Analytics context for durable idempotency receipts
        services.AddModuleReceiptContext<AnalyticsDbContext>("Analytics");

        // Register UnitOfWork for Analytics context
        services.AddScoped<IAnalyticsUnitOfWork, AnalyticsUnitOfWork>();

        // Analytics event store is append-only + auto-projected; no soft-delete
        // cleanup job (events are immutable facts, retained per retention policy).

        // Repositories over the append-only event store + daily projection.
        services.AddScoped<IAnalyticsEventRepository, AnalyticsEventRepository>();
        services.AddScoped<IAnalyticsDailyMetricRepository, AnalyticsDailyMetricRepository>();

        // Internal metric-event recorder (called in-process by any module to append
        // a tenant-scoped analytics event + fold it into the daily operational projection).
        services.AddScoped<IAnalyticsRecorder, AnalyticsRecorder>();

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new AnalyticsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, AnalyticsModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.AnalyticsDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, AnalyticsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, AnalyticsMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, AnalyticsFeatureProvider>();

        return services;
    }
}

/// <summary>
/// Analytics module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class AnalyticsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Analytics", "/api/v1/analytics", "1.0");
    }
}
