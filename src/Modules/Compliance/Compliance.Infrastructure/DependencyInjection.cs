using Compliance.Application;
using Compliance.Application.Abstractions;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.BackgroundJobs;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Persistence.Repositories;
using Compliance.Infrastructure.Providers;
using Compliance.Infrastructure.Reporting;
using Core.Application.Abstractions.Seeding;
using Core.Application.Documents;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Compliance.Infrastructure;

/// <summary>
/// Compliance module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Compliance module services
    /// </summary>
    public static IServiceCollection AddComplianceModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services
        services.AddComplianceApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            ComplianceDbContext,
            SqlServerComplianceDbContext,
            OracleComplianceDbContext,
            PostgreSqlComplianceDbContext
        >(configuration, "Compliance");

        // Register Compliance context in the outbox processing registry
        services.AddOutboxProcessing<ComplianceDbContext>();

        // Register Compliance context for durable idempotency receipts
        services.AddModuleReceiptContext<ComplianceDbContext>("Compliance");

        // Register UnitOfWork for Compliance context
        services.AddScoped<IComplianceUnitOfWork, ComplianceUnitOfWork>();

        // Register repositories — all 10 real compliance domain repositories
        services.AddScoped<IRegulationProfileRepository, RegulationProfileRepository>();
        services.AddScoped<IConsentPurposeRepository, ConsentPurposeRepository>();
        services.AddScoped<IConsentRecordRepository, ConsentRecordRepository>();
        services.AddScoped<IConsentSnapshotRepository, ConsentSnapshotRepository>();
        services.AddScoped<IDataSubjectRequestRepository, DataSubjectRequestRepository>();
        services.AddScoped<IDsrModuleExecutionRepository, DsrModuleExecutionRepository>();
        services.AddScoped<IRetentionPolicyRepository, RetentionPolicyRepository>();
        services.AddScoped<IRetentionExecutionRepository, RetentionExecutionRepository>();
        services.AddScoped<IDataInventoryRepository, DataInventoryRepository>();
        services.AddScoped<IComplianceReportRepository, ComplianceReportRepository>();

        // Register soft-delete cleanup background job
        services.AddScoped<ComplianceSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<ComplianceSoftDeleteCleanupJob>()
        );

        // Register domain-specific background jobs
        services.AddScoped<DsrExecutionJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<DsrExecutionJob>());
        services.AddScoped<DsrEscalationJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<DsrEscalationJob>());
        services.AddScoped<DsrExportCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<DsrExportCleanupJob>());
        services.AddScoped<RetentionEnforcementJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<RetentionEnforcementJob>()
        );
        services.AddScoped<ConsentExpiryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<ConsentExpiryJob>());

        // Register user data anonymization and provision services
        services.AddScoped<
            Core.Application.Abstractions.Compliance.IUserDataProvider,
            ComplianceUserDataProvider
        >();
        services.AddScoped<
            Core.Application.Abstractions.Compliance.IUserDataAnonymizer,
            ComplianceUserDataAnonymizer
        >();

        // Register module-level permission, menu, and feature providers (discovered by DatabaseSeeder / FeatureSeeder)
        services.AddSingleton<IModulePermissionProvider, CompliancePermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, ComplianceMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, ComplianceFeatureProvider>();

        // Register DataTransfer reporting dataset providers
        services.AddScoped<IReportDatasetProvider, ComplianceDashboardReportDatasetProvider>();
        services.AddScoped<IReportDatasetProvider, ComplianceReportDatasetProvider>();

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new ComplianceModuleRegistration());

        // Register startup seeder (orchestrated via DatabaseSeeder / IModuleSeeder)
        services.AddSingleton<IModuleSeeder, ComplianceStartupSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.ComplianceDevDataSeeder>();

        return services;
    }
}

/// <summary>
/// Compliance module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal sealed class ComplianceModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Compliance", "/api/v1/compliance", "1.0");
    }
}
