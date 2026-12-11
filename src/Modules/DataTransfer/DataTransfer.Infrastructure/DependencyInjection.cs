using Core.Application.Abstractions.Seeding;
using Core.Application.Documents;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using DataTransfer.Application;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Infrastructure.BackgroundJobs;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Providers;
using DataTransfer.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure;

/// <summary>
/// DataTransfer module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add DataTransfer module services
    /// </summary>
    public static IServiceCollection AddDataTransferModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddDataTransferApplication();

        // Bind & validate DataTransferOptions
        services
            .AddOptions<DataTransferOptions>()
            .Bind(configuration.GetSection(DataTransferOptions.SectionName));
        services.AddSingleton<
            IValidateOptions<DataTransferOptions>,
            DataTransferOptionsValidator
        >();

        // OpenTelemetry metrics
        services.AddSingleton<DataTransferMetrics>();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            DataTransferDbContext,
            SqlServerDataTransferDbContext,
            OracleDataTransferDbContext,
            PostgreSqlDataTransferDbContext
        >(configuration, "DataTransfer");

        // Register DataTransfer context in the outbox processing registry
        services.AddOutboxProcessing<DataTransferDbContext>();

        // Register DataTransfer context for durable idempotency receipt management
        services.AddModuleReceiptContext<DataTransferDbContext>("DataTransfer");

        // Register UnitOfWork for DataTransfer context
        services.AddScoped<IDataTransferUnitOfWork, DataTransferUnitOfWork>();

        // Register immediate channel worker + cooperative cancellation registry
        services.AddSingleton<DataTransferImmediateWorker>();
        services.AddSingleton<IDataTransferJobWakeupSignal>(sp =>
            sp.GetRequiredService<DataTransferImmediateWorker>()
        );
        services.AddSingleton<IDataTransferCancellationRegistry>(sp =>
            sp.GetRequiredService<DataTransferImmediateWorker>()
        );
        services.AddHostedService(sp => sp.GetRequiredService<DataTransferImmediateWorker>());

        // Register Data Exchange orchestrator (Slice 1)
        services.AddScoped<IDataExchangeOrchestrator, DataExchangeOrchestrator>();

        // Register Reporting & Document Generation services (Slice 2 — strictly non-circular)
        services.AddScoped<IDocumentBrandContextResolver, DocumentBrandContextResolver>();
        services.AddScoped<IDocumentGenerationService, TransactionalDocumentOrchestrator>();
        services.AddScoped<ReportOrchestrator>();
        services.AddScoped<IReportOrchestrator>(sp => sp.GetRequiredService<ReportOrchestrator>());
        services.AddScoped<IReportJobRunner>(sp => sp.GetRequiredService<ReportOrchestrator>());

        // Register background jobs (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<DataTransferSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<DataTransferSoftDeleteCleanupJob>()
        );
        services.AddScoped<DataTransferJobProcessorJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<DataTransferJobProcessorJob>()
        );
        services.AddScoped<DataTransferArtifactCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<DataTransferArtifactCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new DataTransferModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, DataTransferModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.DataTransferDevDataSeeder>();

        // Register permission + feature + menu providers (auto-discovered by DatabaseSeeder at startup)
        services.AddSingleton<IModulePermissionProvider, DataTransferPermissionProvider>();
        services.AddSingleton<IModuleFeatureProvider, DataTransferFeatureProvider>();
        services.AddSingleton<IModuleMenuProvider, DataTransferMenuProvider>();

        return services;
    }
}

/// <summary>
/// DataTransfer module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class DataTransferModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("DataTransfer", "/api/v1/data-transfer", "1.0");
    }
}
